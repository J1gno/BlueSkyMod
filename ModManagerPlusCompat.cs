// ============================================================================
// ModManagerPlusCompat.cs — Optional Integration with ModManagerPlus (#3416)
// ============================================================================
// Uses pure reflection against `ModManagerPlusCore` so:
//   - Zero compile-time or runtime dependency on ModManagerPlusCore.dll
//   - Players without ModManagerPlus experience zero overhead or errors
//   - Players with ModManagerPlus get rich metadata, icy-blue theme accent,
//     custom crystal icon, live runtime & co-op status, feature health & repair
//     hooks, MelonPreferences binding, and one-click safe save uninstallation.
// ============================================================================

using System;
using System.IO;
using System.Reflection;
using System.Text;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.UI.Stations;

namespace BlueSkyMod
{
    public partial class Main
    {
        private static object _mmpMod;
        private static object _mmpUninstallAction;
        private static object _mmpCoreFeature;
        private static object _mmpStationFeature;
        private static object _mmpShopFeature;
        private static Type _mmpToneType;
        private static Type _mmpHealthType;
        private static object _mmpToneInfo, _mmpToneOk, _mmpToneWarn, _mmpToneBad;
        private static object _mmpHealthUnknown, _mmpHealthOk, _mmpHealthDegraded, _mmpHealthOff;
        private static MethodInfo _mmpSetStatusMethod;
        private static MethodInfo _mmpNotifyMethod;
        private static MethodInfo _mmpFeatureReportMethod;
        private static PropertyInfo _mmpActionBusyProp;
        private static byte[] _mmpCrystalIconPng;

        private static bool _mmpShopsReady;
        private static bool _mmpStationReady;

        private static void RegisterModManagerPlus()
        {
            if (_mmpMod != null) return;
            try
            {
                Assembly coreAsm = FindLoadedAssembly("ModManagerPlusCore");
                if (coreAsm == null) return;

                Type mmpType = coreAsm.GetType("ModManagerPlus.Api.Mmp");
                if (mmpType == null) return;

                Type infoType       = coreAsm.GetType("ModManagerPlus.Api.MmpModInfo");
                Type appliesType    = coreAsm.GetType("ModManagerPlus.Api.MmpApplies");
                Type layoutType     = coreAsm.GetType("ModManagerPlus.Api.MmpLayout");
                Type pageLayoutType = coreAsm.GetType("ModManagerPlus.Api.MmpPageLayout");
                _mmpToneType        = coreAsm.GetType("ModManagerPlus.Api.MmpTone");
                _mmpHealthType      = coreAsm.GetType("ModManagerPlus.Api.MmpHealth");

                if (infoType == null || appliesType == null || layoutType == null ||
                    pageLayoutType == null || _mmpToneType == null || _mmpHealthType == null)
                    return;

                _mmpToneInfo       = Enum.Parse(_mmpToneType, "Info");
                _mmpToneOk         = Enum.Parse(_mmpToneType, "Ok");
                _mmpToneWarn       = Enum.Parse(_mmpToneType, "Warn");
                _mmpToneBad        = Enum.Parse(_mmpToneType, "Bad");
                _mmpHealthUnknown  = Enum.Parse(_mmpHealthType, "Unknown");
                _mmpHealthOk       = Enum.Parse(_mmpHealthType, "Ok");
                _mmpHealthDegraded = Enum.Parse(_mmpHealthType, "Degraded");
                _mmpHealthOff      = Enum.Parse(_mmpHealthType, "Off");

#if INSTANT_UNLOCK
                string displayEn = "Blue Sky Mod (Instant Unlock)";
                string displayDe = "Blue Sky Mod (Sofort-Freischaltung)";
#else
                string displayEn = "Blue Sky Mod";
                string displayDe = "Blue Sky Mod";
#endif
                object info = Activator.CreateInstance(infoType, new object[] { "j1gno.blueskymod", displayEn });
                if (info == null) return;

                SetProp(info, "DisplayNameDe", displayDe);
                SetProp(info, "DescriptionEn",
                    "Adds Heavenly Pure Ephedrine, Liquid Meth (Blue), Blue Sky Meth, the exclusive 99.1% Pure effect, 8-language localization, co-op held visuals, and a safe mid-save uninstaller.");
                SetProp(info, "DescriptionDe",
                    "Fügt himmlisches Reines Ephedrin, Flüssiges Meth (Blau), Blue Sky Meth, den exklusiven 99,1%-Rein-Effekt, 8 Sprachen, Koop-Visuals und einen sicheren Mid-Save-Uninstaller hinzu.");
                SetProp(info, "NexusModId", 3235);
                SetProp(info, "NexusGame", "schedule1");
                SetProp(info, "AccentColor", "#3AB2F2");
                SetProp(info, "PreferenceCategories", new[] { "BlueSkyMod" });
                SetProp(info, "IconPng", (Func<byte[]>)GetMmpIconPng);
                SetProp(info, "Changelog", (Func<string>)GetMmpChangelog);

                MethodInfo registerMethod = mmpType.GetMethod("Register", BindingFlags.Public | BindingFlags.Static, null, new[] { infoType }, null);
                if (registerMethod == null) return;

                object mod = registerMethod.Invoke(null, new[] { info });
                if (mod == null)
                {
                    LogWarn("ModManagerPlus.Api.Mmp.Register returned null; falling back to default mod view.");
                    return;
                }

                _mmpMod = mod;
                Type modType = mod.GetType();
                _mmpSetStatusMethod = modType.GetMethod("SetStatus", BindingFlags.Public | BindingFlags.Instance);
                _mmpNotifyMethod    = modType.GetMethod("Notify", BindingFlags.Public | BindingFlags.Instance);

                Invoke(mod, "SetVersionInfo", $"v{ModVersion} ({BuildVariant})");
                SetProp(mod, "OnPageShown", (Action<string>)OnMmpPageShown);

                // Register tracked runtime features with health & one-click repair hooks.
                _mmpCoreFeature = Invoke(mod, "AddFeature", "core_items", "Core Items & Effect", "Kern-Items & Effekt");
                if (_mmpCoreFeature != null)
                {
                    _mmpFeatureReportMethod = _mmpCoreFeature.GetType().GetMethod("Report", BindingFlags.Public | BindingFlags.Instance);
                    SetProp(_mmpCoreFeature, "CanDisable", false);
                    SetProp(_mmpCoreFeature, "Repair", (Func<bool>)RepairCoreItemsFromMmp);
                }

                _mmpStationFeature = Invoke(mod, "AddFeature", "station_recipes", "Chemistry Station & Lab Oven", "Chemiestation & Laborofen");
                if (_mmpStationFeature != null)
                {
                    SetProp(_mmpStationFeature, "CanDisable", false);
                    SetProp(_mmpStationFeature, "Repair", (Func<bool>)RepairStationsFromMmp);
                }

                _mmpShopFeature = Invoke(mod, "AddFeature", "shirley_shops", "Shirley Shop, Delivery & Dead Drops", "Shirley-Shop, Lieferung & Dead Drops");
                if (_mmpShopFeature != null)
                {
                    SetProp(_mmpShopFeature, "CanDisable", false);
                    SetProp(_mmpShopFeature, "Repair", (Func<bool>)RepairShopsFromMmp);
                }

                // Register quick actions rendered below the Features block.
                object resetAction = Invoke(mod, "AddAction", "reset_defaults", "Reset Balance Defaults", "Standardwerte zurücksetzen", (Action)ResetBalanceConfigToDefaults);
                if (resetAction != null)
                {
                    Invoke(resetAction, "EnabledIf", (Func<bool>)CanEditGameplayConfigFromMmp);
                    Invoke(resetAction, "Confirm",
                        "Reset all Blue Sky Mod pricing, production, and effect settings back to defaults?",
                        "Alle Preis-, Produktions- und Effekt-Einstellungen von Blue Sky Mod auf Standardwerte zurücksetzen?");
                }

                _mmpUninstallAction = Invoke(mod, "AddAction", "uninstall_save", "Uninstall From Current Save", "Aus aktuellem Save entfernen", (Action)RequestActiveSaveUninstall);
                if (_mmpUninstallAction != null)
                {
                    _mmpActionBusyProp = _mmpUninstallAction.GetType().GetProperty("Busy", BindingFlags.Public | BindingFlags.Instance);
                    Invoke(_mmpUninstallAction, "EnabledIf", (Func<bool>)CanRunUninstallFromMmp);
                    Invoke(_mmpUninstallAction, "Confirm",
                        "Save progress, create a backup, scrub all Blue Sky Mod data from this save, and return to Main Menu?",
                        "Fortschritt speichern, Backup erstellen, alle Blue-Sky-Mod-Daten aus diesem Spielstand entfernen und ins Hauptmenü zurückkehren?");
                    Invoke(_mmpUninstallAction, "Danger");
                }

                // Build tabbed Main Page layout & sections.
                object mainPage = modType.GetProperty("MainPage", BindingFlags.Public | BindingFlags.Instance)?.GetValue(mod);
                if (mainPage != null)
                {
                    object appliesLive       = Enum.Parse(appliesType, "Live");
                    object appliesReloadSave = Enum.Parse(appliesType, "ReloadSave");
                    object layoutTwoColumns  = Enum.Parse(layoutType, "TwoColumns");
                    object layoutList        = Enum.Parse(layoutType, "List");
                    Func<bool> canEditConfig = CanEditGameplayConfigFromMmp;

                    Invoke(mainPage, "Layout", Enum.Parse(pageLayoutType, "Tabs"));

                    object overview = Invoke(mainPage, "AddSection", "overview", "Overview", "Übersicht");
                    if (overview != null)
                    {
                        Invoke(overview, "Layout", layoutTwoColumns);
                        Invoke(overview, "Info", "build_variant", "Build Variant", "Build-Variante", (Func<string>)(() => BuildVariant));
                        Invoke(overview, "Info", "runtime_state", "Mod Status", "Mod-Status", (Func<string>)GetMmpRuntimeStateText);
                        Invoke(overview, "Info", "session_mode", "Session", "Sitzung", (Func<string>)GetMmpSessionModeText);
                        Invoke(overview, "Info", "config_sync", "Config Sync", "Konfig-Sync", (Func<string>)GetMmpConfigSyncStatusText);
                        Invoke(overview, "Info", "effective_price", "Effective Blue Sky Value", "Effektiver Blue-Sky-Wert", (Func<string>)(() => $"${ActiveConfig.EffectiveBlueSkyPrice:0}"));
                        Invoke(overview, "Info", "active_lang", "Language", "Sprache", (Func<string>)(() => _activeStrings.Code));
                    }

                    object pricing = Invoke(mainPage, "AddSection", "pricing", "Pricing & Economy", "Preise & Wirtschaft");
                    if (pricing != null)
                    {
                        Invoke(pricing, "Layout", layoutList);
                        Invoke(pricing, "Note",
                            "Host / Singleplayer only. Updates live and auto-syncs to co-op clients (clients cannot edit).",
                            "Nur für Host / Einzelspieler. Aktualisiert live und synchronisiert an Koop-Clients (Clients gesperrt).");

                        AddMmpLiveSetting(pricing, "bs_base_price", _prefBlueSkyBasePrice, appliesLive, canEditConfig,
                            "Base market price ($) of Blue Sky Meth before multiplier (default: 450).",
                            "Basis-Marktwert ($) von Blue Sky Meth vor Multiplikator (Standard: 450).");
                        AddMmpLiveSetting(pricing, "bs_price_mult", _prefBlueSkyPriceMultiplier, appliesLive, canEditConfig,
                            "Multiplier applied to Blue Sky and Blue Sky mix base prices (default: 1.0).",
                            "Multiplikator für Blue-Sky- und Blue-Sky-Mix-Basispreise (Standard: 1,0).");
                        AddMmpLiveSetting(pricing, "bs_mix_base_price", _prefBlueSkyMixBasePrice, appliesLive, canEditConfig,
                            "Base price ($) inherited by custom Blue Sky mixes before effect bonuses (default: 340).",
                            "Basispreis ($) für eigene Blue-Sky-Mixe vor Effekt-Boni (Standard: 340).");
                        AddMmpLiveSetting(pricing, "ephedrine_price", _prefPureEphedrinePrice, appliesLive, canEditConfig,
                            "Purchase price ($) of Pure Ephedrine at Shirley's shop, Delivery App, and Dead Drops (default: 150).",
                            "Kaufpreis ($) für Reines Ephedrin in Shirleys Shop, Liefer-App & Dead-Drops (Standard: 150).");
                        AddMmpLiveSetting(pricing, "purity_value_bonus", _prefPurityValueBonus, appliesLive, canEditConfig,
                            "Extra base-value bonus from '99.1% Pure' on mixes (0.35 = +35%, default: 0.35).",
                            "Zusätzlicher Basiswert-Bonus durch '99,1 % rein' bei Mixen (0,35 = +35 %, Standard: 0,35).");
                    }

                    object production = Invoke(mainPage, "AddSection", "production", "Production & Effects", "Produktion & Effekte");
                    if (production != null)
                    {
                        Invoke(production, "Layout", layoutList);
                        Invoke(production, "Note",
                            "Host / Singleplayer only. Syncs live to co-op clients (locked for joining clients).",
                            "Nur für Host / Einzelspieler. Synchronisiert live an Koop-Clients (für beitretende Clients gesperrt).");

                        AddMmpLiveSetting(production, "ephedrine_stack", _prefPureEphedrineStackLimit, appliesLive, canEditConfig,
                            "Maximum stack size for Pure Ephedrine (default: 50).",
                            "Maximale Stapelgröße für Reines Ephedrin (Standard: 50).");
                        AddMmpLiveSetting(production, "lab_oven_yield", _prefLabOvenYield, appliesLive, canEditConfig,
                            "Number of Blue Sky crystals produced per Lab Oven cook (default: 10, max: 20).",
                            "Anzahl produzierter Blue-Sky-Kristalle pro Laborofen-Durchgang (Standard: 10, max. 20).");
                        AddMmpLiveSetting(production, "cook_time_mins", _prefCookTimeMinutes, appliesLive, canEditConfig,
                            "Chemistry Station cook time in in-game minutes (default: 300).",
                            "Kochdauer an der Chemiestation in Spielminuten (Standard: 300).");
                        AddMmpLiveSetting(production, "bs_addictiveness", _prefBlueSkyAddictiveness, appliesLive, canEditConfig,
                            "Addictiveness of Blue Sky and '99.1% Pure' (1.0 = 100%, default: 1.0).",
                            "Suchtpotenzial von Blue Sky und '99,1 % rein' (1,0 = 100 %, Standard: 1,0).");
                        AddMmpLiveSetting(production, "player_speed_mult", _prefPlayerSpeedMultiplier, appliesLive, canEditConfig,
                            "Player movement speed multiplier while high on Blue Sky (1.35 = +35%, default: 1.35).",
                            "Spieler-Laufgeschwindigkeits-Multiplikator unter Blue Sky (1,35 = +35 %, Standard: 1,35).");
                        AddMmpLiveSetting(production, "player_fov_boost", _prefPlayerFovBoost, appliesLive, canEditConfig,
                            "Extra camera FOV in degrees while high on Blue Sky (0 disables, default: 10).",
                            "Zusätzliches Sichtfeld (FOV) in Grad unter Blue Sky (0 deaktiviert, Standard: 10).");
                        AddMmpLiveSetting(production, "player_cam_shake", _prefPlayerCameraShake, appliesLive, canEditConfig,
                            "Initial camera shake intensity on hit (0 disables, default: 0.28).",
                            "Anfängliches Kamerawackeln beim Konsum (0 deaktiviert, Standard: 0,28).");
                        AddMmpLiveSetting(production, "player_vis_intensity", _prefPlayerVisualIntensity, appliesLive, canEditConfig,
                            "Post-processing intensity for saturation, chromatic aberration & bloom (0 disables, default: 1.0).",
                            "Post-Processing-Intensität für Sättigung, chromatische Aberration & Bloom (0 deaktiviert, Standard: 1,0).");
                        AddMmpLiveSetting(production, "npc_speed_mult", _prefNpcSpeedMultiplier, appliesLive, canEditConfig,
                            "NPC/customer walk speed multiplier when using Blue Sky (default: 1.85).",
                            "Laufgeschwindigkeits-Multiplikator für Kunden/NPCs unter Blue Sky (Standard: 1,85).");
                    }

                    object maintenance = Invoke(mainPage, "AddSection", "maintenance", "Safe Uninstall", "Sichere Deinstallation");
                    if (maintenance != null)
                    {
                        Invoke(maintenance, "Layout", layoutList);
                        Invoke(maintenance, "Note",
                            "Backups are saved to UserData\\BlueSkyMod_Backups before scrubbing. Host / Singleplayer only for live uninstall.",
                            "Backups werden vor dem Bereinigen unter UserData\\BlueSkyMod_Backups erstellt. Live-Deinstallation nur für Host / Einzelspieler.");

                        if (_prefUninstallOnNextLoad != null)
                        {
                            object prefEl = Invoke(maintenance, "Setting", "uninstall_next_load", _prefUninstallOnNextLoad);
                            if (prefEl != null)
                            {
                                Invoke(prefEl, "Applies", appliesReloadSave);
                                Invoke(prefEl, "Hint",
                                    "When enabled, the next loaded save is backed up and scrubbed before loading, then this resets to false.",
                                    "Wenn aktiv, wird der nächste geladene Spielstand gesichert, bereinigt und der Schalter zurückgesetzt.");
                            }
                        }
                    }
                }

                UpdateModManagerPlusStatus();
                LogMsg("Registered Blue Sky Mod with ModManagerPlus.");
            }
            catch (Exception ex)
            {
                LogWarn($"ModManagerPlus integration skipped: {ex.Message}");
            }
        }

        private static void UnregisterModManagerPlus()
        {
            if (_mmpMod == null) return;
            try { Invoke(_mmpMod, "Unregister"); }
            catch { }
            finally
            {
                _mmpMod = null;
                _mmpUninstallAction = null;
                _mmpCoreFeature = null;
                _mmpStationFeature = null;
                _mmpShopFeature = null;
                _mmpSetStatusMethod = null;
                _mmpNotifyMethod = null;
                _mmpFeatureReportMethod = null;
                _mmpActionBusyProp = null;
            }
        }

        private static void UpdateModManagerPlusStatus()
        {
            if (_mmpMod == null) return;
            try
            {
                SetMmpUninstallBusy(_uninstallRunning);

                var lm = Singleton<LoadManager>.Instance;
                bool gameLoaded = lm != null && lm.IsGameLoaded;

                if (_uninstallRunning)
                {
                    SetMmpStatus("Warn", "Uninstalling from save...", "Deinstallation läuft...");
                    return;
                }

                if (_suppressInjectionThisLoad)
                {
                    SetMmpStatus("Warn", "Uninstall mode active (ready to remove DLL)", "Deinstallationsmodus aktiv (DLL kann entfernt werden)");
                    ReportMmpFeature(_mmpCoreFeature, "Off", "Suppressed for safe mod removal.", "Für sichere Entfernung deaktiviert.");
                    ReportMmpFeature(_mmpStationFeature, "Off", "Suppressed for safe mod removal.", "Für sichere Entfernung deaktiviert.");
                    ReportMmpFeature(_mmpShopFeature, "Off", "Suppressed for safe mod removal.", "Für sichere Entfernung deaktiviert.");
                    return;
                }

                if (!gameLoaded)
                {
                    SetMmpStatus("Info", "Ready on Main Menu", "Bereit im Hauptmenü");
                    ReportMmpFeature(_mmpCoreFeature, "Unknown", "Waiting for a save to load.", "Wartet auf einen Spielstand.");
                    ReportMmpFeature(_mmpStationFeature, "Unknown", "Waiting for a save to load.", "Wartet auf einen Spielstand.");
                    ReportMmpFeature(_mmpShopFeature, "Unknown", "Waiting for a save to load.", "Wartet auf einen Spielstand.");
                    return;
                }

                if (_definitionsReady)
                    ReportMmpFeature(_mmpCoreFeature, "Ok", "Pure Ephedrine, Liquid Meth (Blue), Blue Sky & 99.1% Pure active.", "Alle Blue-Sky-Items & Effekt 99,1 % rein aktiv.");
                else
                    ReportMmpFeature(_mmpCoreFeature, "Degraded", "Core definitions not ready yet.", "Kern-Definitionen noch nicht bereit.");

                if (_labRecipe != null && _mmpStationReady)
                    ReportMmpFeature(_mmpStationFeature, "Ok", "Blue Meth recipe active in Chemistry Station & Lab Oven.", "Rezept in Chemiestation & Laborofen aktiv.");
                else if (_labRecipe != null)
                    ReportMmpFeature(_mmpStationFeature, "Ok", "Blue Meth recipe ready (injects on station open).", "Rezept bereit (wird beim Öffnen eingefügt).");
                else
                    ReportMmpFeature(_mmpStationFeature, "Degraded", "Blue Meth station recipe not created yet.", "Stationsrezept noch nicht erstellt.");

                if (_mmpShopsReady)
                    ReportMmpFeature(_mmpShopFeature, "Ok", "Pure Ephedrine active in Shirley's shop, Delivery App & dead drops.", "Reines Ephedrin in Shirleys Shop, Liefer-App & Dead-Drops aktiv.");
                else
                    ReportMmpFeature(_mmpShopFeature, "Degraded", "Waiting for Shirley's shop / Delivery App to finish initializing.", "Wartet auf Initialisierung von Shirleys Shop / Liefer-App.");

                if (_definitionsReady && _labRecipe != null)
                    SetMmpStatus("Ok", $"Active ({GetMmpSessionModeText()})", $"Aktiv ({GetMmpSessionModeText()})");
                else
                    SetMmpStatus("Warn", "Initializing in-game...", "Wird im Spiel initialisiert...");
            }
            catch { }
        }

        private static void SetMmpUninstallBusy(bool busy)
        {
            if (_mmpUninstallAction == null || _mmpActionBusyProp == null) return;
            try { _mmpActionBusyProp.SetValue(_mmpUninstallAction, busy); }
            catch { }
        }

        private static object GetCachedMmpTone(string toneName)
        {
            return toneName switch
            {
                "Ok"   => _mmpToneOk,
                "Warn" => _mmpToneWarn,
                "Bad"  => _mmpToneBad,
                _      => _mmpToneInfo
            };
        }

        private static object GetCachedMmpHealth(string healthName)
        {
            return healthName switch
            {
                "Ok"       => _mmpHealthOk,
                "Degraded" => _mmpHealthDegraded,
                "Off"      => _mmpHealthOff,
                _          => _mmpHealthUnknown
            };
        }

        private static void SetMmpStatus(string toneName, string textEn, string textDe)
        {
            if (_mmpMod == null || _mmpSetStatusMethod == null) return;
            object tone = GetCachedMmpTone(toneName);
            if (tone == null) return;
            try { _mmpSetStatusMethod.Invoke(_mmpMod, new[] { tone, textEn, textDe }); }
            catch { }
        }

        private static void MmpNotify(string toneName, string textEn, string textDe)
        {
            if (_mmpMod == null || _mmpNotifyMethod == null) return;
            object tone = GetCachedMmpTone(toneName);
            if (tone == null) return;
            try { _mmpNotifyMethod.Invoke(_mmpMod, new[] { tone, textEn, textDe }); }
            catch { }
        }

        private static void ReportMmpFeature(object feature, string healthName, string reasonEn, string reasonDe)
        {
            if (feature == null || _mmpFeatureReportMethod == null) return;
            object health = GetCachedMmpHealth(healthName);
            if (health == null) return;
            try { _mmpFeatureReportMethod.Invoke(feature, new[] { health, reasonEn, reasonDe }); }
            catch { }
        }

        private static bool CanRunUninstallFromMmp()
        {
            if (_uninstallRunning || _suppressInjectionThisLoad) return false;
            try
            {
                var lm = Singleton<LoadManager>.Instance;
                if (lm == null || !lm.IsGameLoaded) return false;

                var pm = NetworkSingleton<ProductManager>.Instance;
                if (pm != null && pm.IsClientInitialized && !pm.IsServerInitialized)
                    return false;

                string saveFolder = lm.ActiveSaveInfo?.SavePath;
                if (string.IsNullOrEmpty(saveFolder))
                    saveFolder = lm.LoadedGameFolderPath;

                // Pure in-memory check (no Directory.Exists disk I/O during UI refresh);
                // RequestActiveSaveUninstall still verifies directory existence before running.
                return !string.IsNullOrEmpty(saveFolder) && !IsProtectedGamePath(saveFolder);
            }
            catch { return false; }
        }

        private static void AddMmpLiveSetting(
            object section, string id, object prefEntry, object appliesLive,
            Func<bool> enabledIf, string hintEn, string hintDe)
        {
            if (section == null || prefEntry == null) return;
            object el = Invoke(section, "Setting", id, prefEntry);
            if (el == null) return;
            if (appliesLive != null) Invoke(el, "Applies", appliesLive);
            if (enabledIf != null)   Invoke(el, "EnabledIf", enabledIf);
            Invoke(el, "Hint", hintEn, hintDe);
        }

        private static bool CanEditGameplayConfigFromMmp()
        {
            return !_uninstallRunning && !IsMultiplayerClient();
        }

        private static void OnMmpPageShown(string pageId)
        {
            if (_mmpMod == null) return;
            try
            {
                if (!_uninstallRunning && !_suppressInjectionThisLoad &&
                    _postLoadToken == null && _shopToken == null && CoreSystemsReady())
                {
                    var lm = Singleton<LoadManager>.Instance;
                    if (lm != null && lm.IsGameLoaded)
                    {
                        SyncLobbyConfig();

                        if (!_mmpStationReady && _labRecipe != null)
                            _mmpStationReady = TryInjectSingletonStationCanvas();
                        if (!_mmpShopsReady && PristinePseudo != null)
                            _mmpShopsReady = TryInjectPristinePseudoIntoShops();
                    }
                }
                UpdateModManagerPlusStatus();
            }
            catch { }
        }

        private static bool RepairCoreItemsFromMmp()
        {
            if (_suppressInjectionThisLoad || !CoreSystemsReady()) return false;
            try
            {
                EnsureCoreDefinitionsCreated(false);
                UpdateModManagerPlusStatus();
                return _definitionsReady;
            }
            catch { return false; }
        }

        private static bool RepairStationsFromMmp()
        {
            if (_suppressInjectionThisLoad || !CoreSystemsReady()) return false;
            try
            {
                if (_labRecipe == null) CreateAndRegisterRecipes();
                _mmpStationReady = TryInjectSingletonStationCanvas();
                UpdateModManagerPlusStatus();
                return _labRecipe != null;
            }
            catch { return false; }
        }

        private static bool RepairShopsFromMmp()
        {
            if (_suppressInjectionThisLoad || PristinePseudo == null) return false;
            try
            {
                _mmpShopsReady = TryInjectPristinePseudoIntoShops();
                UpdateModManagerPlusStatus();
                return _mmpShopsReady;
            }
            catch { return false; }
        }

        private static string GetMmpRuntimeStateText()
        {
            if (_uninstallRunning) return "Uninstalling...";
            if (_suppressInjectionThisLoad) return "Uninstall Mode (Disabled)";
            try
            {
                var lm = Singleton<LoadManager>.Instance;
                if (lm == null || !lm.IsGameLoaded) return "Menu (Idle)";
                return _definitionsReady ? "Active" : "Initializing...";
            }
            catch { return "Idle"; }
        }

        private static string GetMmpSessionModeText()
        {
            try
            {
                var lm = Singleton<LoadManager>.Instance;
                if (lm == null || !lm.IsGameLoaded) return "Main Menu";
                var pm = NetworkSingleton<ProductManager>.Instance;
                if (pm == null) return "Singleplayer";
                if (pm.IsServerInitialized && pm.IsClientInitialized) return "Host / Singleplayer";
                if (pm.IsClientInitialized) return "Multiplayer Client";
                return "Singleplayer";
            }
            catch { return "Unknown"; }
        }

        private static string GetMmpChangelog()
        {
            return
                $"v{ModVersion} ({BuildVariant})\n" +
                "- Supports Schedule I 0.4.9.\n" +
                "- Fixed co-op sync: host settings now actually reach every player, including late joiners and lobbies opened mid-game.\n" +
                "- Only the host can change Blue Sky settings; the host's Standard/Instant Unlock variant applies to everyone.\n" +
                "- Clients can't buy Pure Ephedrine until the host's settings arrive, so prices never mismatch.\n" +
                "- The host is told when a player has no Blue Sky Mod or a different version.\n" +
                "- Asking prices stay within the game's $999 cap and follow price and 99.1% Pure bonus changes, also ones made in the main menu.\n" +
                "- Lab Oven yield is limited to 20: larger batches could never be collected.\n" +
                "- Uninstall also cleans supplier order messages, reports files it could not clean, and the mod turns back on for restored backups.\n" +
                "- All players need v1.9.7.";
        }

        private static Assembly FindLoadedAssembly(string simpleName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    if (string.Equals(assemblies[i].GetName().Name, simpleName, StringComparison.OrdinalIgnoreCase))
                        return assemblies[i];
                }
                catch { }
            }
            return null;
        }

        private static void SetProp(object target, string propName, object value)
        {
            target?.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance)?.SetValue(target, value);
        }

        private static object Invoke(object target, string methodName, params object[] args)
        {
            if (target == null) return null;
            var methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < methods.Length; i++)
            {
                var m = methods[i];
                if (m.Name != methodName) continue;
                var ps = m.GetParameters();
                if (ps.Length != args.Length) continue;
                bool match = true;
                for (int j = 0; j < ps.Length; j++)
                {
                    if (args[j] == null)
                    {
                        if (ps[j].ParameterType.IsValueType && Nullable.GetUnderlyingType(ps[j].ParameterType) == null)
                        {
                            match = false;
                            break;
                        }
                    }
                    else if (!ps[j].ParameterType.IsInstanceOfType(args[j]))
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return m.Invoke(target, args);
            }
            return null;
        }

        // Generates a clean 32x32 icy-blue Blue Sky crystal PNG icon in pure C# (no Unity Texture2D/ImageConversion needed).
        private static byte[] GetMmpIconPng()
        {
            if (_mmpCrystalIconPng != null) return _mmpCrystalIconPng;

            const int w = 32;
            const int h = 32;
            byte[] raw = new byte[h * (1 + w * 4)];

            for (int y = 0; y < h; y++)
            {
                int rowStart = y * (1 + w * 4);
                raw[rowStart] = 0; // PNG filter type 0 (None)
                float ny = (y - 15.5f) / 14f;

                for (int x = 0; x < w; x++)
                {
                    float nx = (x - 15.5f) / 14f;
                    // Slanted faceted crystal diamond silhouette.
                    float u = nx * 0.86f + ny * 0.50f;
                    float v = -nx * 0.50f + ny * 0.86f;
                    float dist = Math.Abs(u) * 1.65f + Math.Abs(v) * 0.92f;

                    int px = rowStart + 1 + x * 4;
                    if (dist > 1.02f)
                    {
                        raw[px] = raw[px + 1] = raw[px + 2] = raw[px + 3] = 0;
                        continue;
                    }

                    float alpha = dist > 0.92f ? (1.02f - dist) / 0.10f : 1f;
                    // Facet shading: bright icy highlight on upper-left facet, deeper cyan on lower-right.
                    float shade = u < 0f
                        ? (v < 0f ? 1.15f : 0.95f)
                        : (v < 0f ? 0.85f : 0.68f);
                    if (dist < 0.35f) shade += 0.12f;

                    byte r = (byte)Math.Clamp((int)(110f * shade), 0, 255);
                    byte g = (byte)Math.Clamp((int)(205f * shade), 0, 255);
                    byte b = (byte)Math.Clamp((int)(248f * shade), 0, 255);
                    byte a = (byte)Math.Clamp((int)(alpha * 255f), 0, 255);

                    raw[px]     = r;
                    raw[px + 1] = g;
                    raw[px + 2] = b;
                    raw[px + 3] = a;
                }
            }

            _mmpCrystalIconPng = EncodeUncompressedPng(w, h, raw);
            return _mmpCrystalIconPng;
        }

        private static byte[] EncodeUncompressedPng(int width, int height, byte[] scanlines)
        {
            using var ms = new MemoryStream();
            // PNG signature
            ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);

            // IHDR
            byte[] ihdr = new byte[13];
            WriteBE32(ihdr, 0, width);
            WriteBE32(ihdr, 4, height);
            ihdr[8] = 8; // bit depth
            ihdr[9] = 6; // RGBA
            WritePngChunk(ms, "IHDR", ihdr);

            // IDAT (zlib header + single uncompressed DEFLATE stored block + Adler-32)
            using (var z = new MemoryStream())
            {
                z.WriteByte(0x78);
                z.WriteByte(0x01);
                int pos = 0;
                while (pos < scanlines.Length)
                {
                    int blockLen = Math.Min(65535, scanlines.Length - pos);
                    bool final = (pos + blockLen) >= scanlines.Length;
                    z.WriteByte((byte)(final ? 0x01 : 0x00));
                    z.WriteByte((byte)(blockLen & 0xFF));
                    z.WriteByte((byte)((blockLen >> 8) & 0xFF));
                    int nlen = ~blockLen & 0xFFFF;
                    z.WriteByte((byte)(nlen & 0xFF));
                    z.WriteByte((byte)((nlen >> 8) & 0xFF));
                    z.Write(scanlines, pos, blockLen);
                    pos += blockLen;
                }

                uint adler = ComputeAdler32(scanlines);
                byte[] ab = new byte[4];
                WriteBE32(ab, 0, (int)adler);
                z.Write(ab, 0, 4);
                WritePngChunk(ms, "IDAT", z.ToArray());
            }

            WritePngChunk(ms, "IEND", Array.Empty<byte>());
            return ms.ToArray();
        }

        private static void WritePngChunk(MemoryStream ms, string type, byte[] data)
        {
            byte[] len = new byte[4];
            WriteBE32(len, 0, data.Length);
            ms.Write(len, 0, 4);

            byte[] typeBytes = Encoding.ASCII.GetBytes(type);
            ms.Write(typeBytes, 0, 4);
            if (data.Length > 0)
                ms.Write(data, 0, data.Length);

            uint crc = ComputeCrc32(typeBytes, data);
            byte[] crcBytes = new byte[4];
            WriteBE32(crcBytes, 0, (int)crc);
            ms.Write(crcBytes, 0, 4);
        }

        private static void WriteBE32(byte[] buf, int offset, int val)
        {
            buf[offset]     = (byte)((val >> 24) & 0xFF);
            buf[offset + 1] = (byte)((val >> 16) & 0xFF);
            buf[offset + 2] = (byte)((val >> 8) & 0xFF);
            buf[offset + 3] = (byte)(val & 0xFF);
        }

        private static uint ComputeAdler32(byte[] data)
        {
            uint a = 1, b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                a = (a + data[i]) % 65521;
                b = (b + a) % 65521;
            }
            return (b << 16) | a;
        }

        private static uint ComputeCrc32(byte[] typeBytes, byte[] data)
        {
            uint crc = 0xFFFFFFFFu;
            crc = UpdateCrc32(crc, typeBytes);
            crc = UpdateCrc32(crc, data);
            return crc ^ 0xFFFFFFFFu;
        }

        private static uint UpdateCrc32(uint crc, byte[] bytes)
        {
            for (int i = 0; i < bytes.Length; i++)
            {
                crc ^= bytes[i];
                for (int k = 0; k < 8; k++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : (crc >> 1);
            }
            return crc;
        }
    }
}
