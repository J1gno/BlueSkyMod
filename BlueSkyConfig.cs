// ============================================================================
// BlueSkyConfig.cs — Real-Time MelonPreferences Config & Steam Lobby MP Sync
// ============================================================================
// Exposes all modifiable Blue Sky Mod gameplay values via standard MelonPreferences
// under `[BlueSkyMod]` in `UserData/MelonPreferences.cfg`, so they automatically
// appear and update in real time in:
//   - ModManagerPlus (Insert) with native sliders and live badges
//   - Mod Manager - Phone App (#397) and ModsApp (auto-detected MelonPreferences)
//   - Manual edits to UserData/MelonPreferences.cfg
//
// Multiplayer sync (zero extra dependencies):
//   - The Lobby Host publishes active gameplay config and build variant to Schedule I's
//     native Steam Lobby metadata (`SteamMatchmaking.SetLobbyData("blueskymod_cfg", ...)`).
//   - Joined multiplayer clients pull and apply the Host's config in memory
//     without overwriting their local `MelonPreferences.cfg`, and automatically
//     revert to local config when returning to the Main Menu / Singleplayer.
// ============================================================================

using System;
using System.Collections;
using System.IO;
using MelonLoader;
using MelonLoader.Preferences;
using UnityEngine;

using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.FX;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Networking;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.StationFramework;
using Il2CppScheduleOne.Tools;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone.Delivery;
using Il2CppScheduleOne.UI.Phone.ProductManagerApp;
using Il2CppScheduleOne.UI.Shop;
using Il2CppScheduleOne.UI.Stations;
using Il2CppSteamworks;

namespace BlueSkyMod
{
    public partial class Main
    {
        private const string LobbyConfigKey = "blueskymod_cfg";
        private const string LobbyVersionKey = "blueskymod_ver";
        private const int VersionWarnPolls = 8; // ~12 s, so a player who just joined has time to report

        // Pricing & Economy preferences
        private static MelonPreferences_Entry<float> _prefBlueSkyBasePrice;
        private static MelonPreferences_Entry<float> _prefBlueSkyPriceMultiplier;
        private static MelonPreferences_Entry<float> _prefBlueSkyMixBasePrice;
        private static MelonPreferences_Entry<float> _prefPureEphedrinePrice;
        private static MelonPreferences_Entry<float> _prefPurityValueBonus;

        // Production & Item preferences
        private static MelonPreferences_Entry<int>   _prefPureEphedrineStackLimit;
        private static MelonPreferences_Entry<int>   _prefLabOvenYield;
        private static MelonPreferences_Entry<int>   _prefCookTimeMinutes;

        // 99.1% Pure Consumption Effect preferences
        private static MelonPreferences_Entry<float> _prefBlueSkyAddictiveness;
        private static MelonPreferences_Entry<float> _prefPlayerSpeedMultiplier;
        private static MelonPreferences_Entry<float> _prefPlayerFovBoost;
        private static MelonPreferences_Entry<float> _prefPlayerCameraShake;
        private static MelonPreferences_Entry<float> _prefPlayerVisualIntensity;
        private static MelonPreferences_Entry<float> _prefNpcSpeedMultiplier;

        private static BlueSkyConfigValues _localConfig = BlueSkyConfigValues.Defaults;
        private static BlueSkyConfigValues? _hostSyncedConfig;
        private static bool _joiningAsClient;
        // Settings the loaded save's asking prices were last matched to (restored from the save folder on load).
        private static BlueSkyConfigValues _askingPriceConfig = BlueSkyConfigValues.Defaults;
        private static bool _savedPricesLoaded; // earlier than LoadManager.IsGameLoaded, which waits for the loading screen
        private static bool _localPlayerHighOnBlueSky;
        private static bool _suppressConfigCallbacks;

        private static object _lobbySyncToken;
        private static ulong _syncedLobbyId;
        private static object _networkSyncDebounceToken;
        private static string _lastPublishedLobbyPayload;
        private static string _lastReceivedLobbyPayload;
        private static readonly System.Collections.Generic.Dictionary<ulong, int> _versionMismatchPolls =
            new System.Collections.Generic.Dictionary<ulong, int>();
        private static readonly WaitForSecondsRealtime _lobbyPollWait = new WaitForSecondsRealtime(1.5f);
        private static readonly WaitForSecondsRealtime _networkSyncDebounceWait = new WaitForSecondsRealtime(0.25f);
        private static readonly System.Collections.Generic.Dictionary<string, float> _pendingListingPrices =
            new System.Collections.Generic.Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        // Strict host authority in multiplayer: joining clients NEVER apply their own local
        // MelonPreferences (they use only the Host's synced config, or defaults until received).
        private static BlueSkyConfigValues ActiveConfig =>
            IsMultiplayerClient()
                ? (_hostSyncedConfig ?? BlueSkyConfigValues.Defaults)
                : _localConfig;

        private static void InitConfigPreferences()
        {
            _prefsCategory = MelonPreferences.CreateCategory("BlueSkyMod", "Blue Sky Mod");

            // Pricing & Economy
            _prefBlueSkyBasePrice = CreateConfigEntry(
                "BlueSkyBasePrice", BlueSkyConfigValues.DefaultBlueSkyBasePrice,
                "Blue Sky Base Price",
                "Base market value ($) of Blue Sky Meth before Price Multiplier is applied.",
                BlueSkyConfigValues.MinBasePrice, BlueSkyConfigValues.MaxBasePrice);

            _prefBlueSkyPriceMultiplier = CreateConfigEntry(
                "BlueSkyPriceMultiplier", BlueSkyConfigValues.DefaultBlueSkyPriceMultiplier,
                "Blue Sky Price Multiplier",
                "Multiplier applied to Blue Sky Meth and Blue Sky mix base prices (e.g. 1.5 = +50%).",
                BlueSkyConfigValues.MinPriceMult, BlueSkyConfigValues.MaxPriceMult);

            _prefBlueSkyMixBasePrice = CreateConfigEntry(
                "BlueSkyMixBasePrice", BlueSkyConfigValues.DefaultBlueSkyMixBasePrice,
                "Blue Sky Mix Base Price",
                "Base price ($) inherited by custom mixes made from Blue Sky before effect bonuses.",
                BlueSkyConfigValues.MinBasePrice, BlueSkyConfigValues.MaxBasePrice);

            _prefPureEphedrinePrice = CreateConfigEntry(
                "PureEphedrinePrice", BlueSkyConfigValues.DefaultPureEphedrinePrice,
                "Pure Ephedrine Price",
                "Purchase price ($) of Pure Ephedrine in Shirley's shop, Delivery App, and Dead Drops.",
                BlueSkyConfigValues.MinEphedrinePrice, BlueSkyConfigValues.MaxEphedrinePrice);

            _prefPurityValueBonus = CreateConfigEntry(
                "PurityValueBonus", BlueSkyConfigValues.DefaultPurityValueBonus,
                "99.1% Pure Value Bonus",
                "Extra base-value multiplier added by the '99.1% Pure' effect on mixes (0.35 = +35%).",
                BlueSkyConfigValues.MinPurityBonus, BlueSkyConfigValues.MaxPurityBonus);

            // Production & Items
            _prefPureEphedrineStackLimit = CreateConfigEntry(
                "PureEphedrineStackLimit", BlueSkyConfigValues.DefaultPureEphedrineStackLimit,
                "Pure Ephedrine Stack Limit",
                "Maximum number of Pure Ephedrine units per inventory stack.",
                BlueSkyConfigValues.MinStackLimit, BlueSkyConfigValues.MaxStackLimit);

            _prefLabOvenYield = CreateConfigEntry(
                "LabOvenYield", BlueSkyConfigValues.DefaultLabOvenYield,
                "Lab Oven Yield",
                "Number of Blue Sky Meth crystals produced per Lab Oven batch (max 20: one full output slot).",
                BlueSkyConfigValues.MinLabOvenYield, BlueSkyConfigValues.MaxLabOvenYield);

            _prefCookTimeMinutes = CreateConfigEntry(
                "CookTimeMinutes", BlueSkyConfigValues.DefaultCookTimeMinutes,
                "Chemistry Station Cook Time (Mins)",
                "In-game minutes required to cook Liquid Meth (Blue) at the Chemistry Station.",
                BlueSkyConfigValues.MinCookTimeMins, BlueSkyConfigValues.MaxCookTimeMins);

            // 99.1% Pure Consumption Effects
            _prefBlueSkyAddictiveness = CreateConfigEntry(
                "BlueSkyAddictiveness", BlueSkyConfigValues.DefaultBlueSkyAddictiveness,
                "Blue Sky Addictiveness",
                "Addictiveness of Blue Sky Meth and the '99.1% Pure' effect (1.0 = 100%).",
                BlueSkyConfigValues.MinAddictiveness, BlueSkyConfigValues.MaxAddictiveness);

            _prefPlayerSpeedMultiplier = CreateConfigEntry(
                "PlayerSpeedMultiplier", BlueSkyConfigValues.DefaultPlayerSpeedMultiplier,
                "Player Speed Multiplier",
                "Player movement speed multiplier while using Blue Sky (1.35 = +35% speed).",
                BlueSkyConfigValues.MinPlayerSpeed, BlueSkyConfigValues.MaxPlayerSpeed);

            _prefPlayerFovBoost = CreateConfigEntry(
                "PlayerFovBoost", BlueSkyConfigValues.DefaultPlayerFovBoost,
                "Player FOV Boost",
                "Extra camera FOV (degrees) while using Blue Sky (0 disables FOV change).",
                BlueSkyConfigValues.MinFovBoost, BlueSkyConfigValues.MaxFovBoost);

            _prefPlayerCameraShake = CreateConfigEntry(
                "PlayerCameraShake", BlueSkyConfigValues.DefaultPlayerCameraShake,
                "Player Hit Camera Shake",
                "Initial camera shake intensity when taking a hit (0 disables shake).",
                BlueSkyConfigValues.MinCameraShake, BlueSkyConfigValues.MaxCameraShake);

            _prefPlayerVisualIntensity = CreateConfigEntry(
                "PlayerVisualIntensity", BlueSkyConfigValues.DefaultPlayerVisualIntensity,
                "Player Visual FX Intensity",
                "Multiplier for saturation, chromatic aberration, and bloom post-FX (0 disables post-FX).",
                BlueSkyConfigValues.MinVisualIntensity, BlueSkyConfigValues.MaxVisualIntensity);

            _prefNpcSpeedMultiplier = CreateConfigEntry(
                "NpcSpeedMultiplier", BlueSkyConfigValues.DefaultNpcSpeedMultiplier,
                "NPC Walk Speed Multiplier",
                "Customer/NPC walk speed multiplier when consuming Blue Sky (Host / Singleplayer).",
                BlueSkyConfigValues.MinNpcSpeed, BlueSkyConfigValues.MaxNpcSpeed);

            // Maintenance / Safe Uninstall
            _prefUninstallOnNextLoad = _prefsCategory.CreateEntry(
                "UninstallOnNextLoad",
                false,
                "Uninstall On Next Load",
                "Set to true before loading a save to back up and scrub all Blue Sky Mod data from that save so the mod can be safely removed. Resets to false automatically.");

            RefreshLocalConfigFromPreferences();
        }

        private static MelonPreferences_Entry<float> CreateConfigEntry(
            string id, float defaultValue, string displayName, string description, float min, float max)
        {
            var entry = _prefsCategory.CreateEntry(
                id, defaultValue, displayName, description,
                validator: new ValueRange<float>(min, max));
            entry.OnEntryValueChanged.Subscribe((oldVal, newVal) => OnLocalConfigPreferenceChanged(entry, oldVal));
            return entry;
        }

        private static MelonPreferences_Entry<int> CreateConfigEntry(
            string id, int defaultValue, string displayName, string description, int min, int max)
        {
            var entry = _prefsCategory.CreateEntry(
                id, defaultValue, displayName, description,
                validator: new ValueRange<int>(min, max));
            entry.OnEntryValueChanged.Subscribe((oldVal, newVal) => OnLocalConfigPreferenceChanged(entry, oldVal));
            return entry;
        }

        private static void RefreshLocalConfigFromPreferences()
        {
            _localConfig = new BlueSkyConfigValues
            {
                BlueSkyBasePrice        = _prefBlueSkyBasePrice?.Value        ?? BlueSkyConfigValues.DefaultBlueSkyBasePrice,
                BlueSkyPriceMultiplier  = _prefBlueSkyPriceMultiplier?.Value  ?? BlueSkyConfigValues.DefaultBlueSkyPriceMultiplier,
                BlueSkyMixBasePrice     = _prefBlueSkyMixBasePrice?.Value     ?? BlueSkyConfigValues.DefaultBlueSkyMixBasePrice,
                PureEphedrinePrice      = _prefPureEphedrinePrice?.Value      ?? BlueSkyConfigValues.DefaultPureEphedrinePrice,
                PurityValueBonus        = _prefPurityValueBonus?.Value        ?? BlueSkyConfigValues.DefaultPurityValueBonus,
                PureEphedrineStackLimit = _prefPureEphedrineStackLimit?.Value ?? BlueSkyConfigValues.DefaultPureEphedrineStackLimit,
                LabOvenYield            = _prefLabOvenYield?.Value            ?? BlueSkyConfigValues.DefaultLabOvenYield,
                CookTimeMinutes         = _prefCookTimeMinutes?.Value         ?? BlueSkyConfigValues.DefaultCookTimeMinutes,
                BlueSkyAddictiveness    = _prefBlueSkyAddictiveness?.Value    ?? BlueSkyConfigValues.DefaultBlueSkyAddictiveness,
                PlayerSpeedMultiplier   = _prefPlayerSpeedMultiplier?.Value   ?? BlueSkyConfigValues.DefaultPlayerSpeedMultiplier,
                PlayerFovBoost          = _prefPlayerFovBoost?.Value          ?? BlueSkyConfigValues.DefaultPlayerFovBoost,
                PlayerCameraShake       = _prefPlayerCameraShake?.Value       ?? BlueSkyConfigValues.DefaultPlayerCameraShake,
                PlayerVisualIntensity   = _prefPlayerVisualIntensity?.Value   ?? BlueSkyConfigValues.DefaultPlayerVisualIntensity,
                NpcSpeedMultiplier      = _prefNpcSpeedMultiplier?.Value      ?? BlueSkyConfigValues.DefaultNpcSpeedMultiplier,
                InstantUnlock           = IsInstantUnlockBuild
            }.Clamped();
        }

        private static void OnLocalConfigPreferenceChanged<T>(MelonPreferences_Entry<T> entry, T previousValue)
        {
            if (_suppressConfigCallbacks) return;

            // Enforce strict Host-only editing in multiplayer across all preference editors
            // (ModManagerPlus, Mod Manager - Phone App, ModsApp, etc.): immediately revert client edits.
            if (IsMultiplayerClient())
            {
                _suppressConfigCallbacks = true;
                try { entry.Value = previousValue; }
                finally { _suppressConfigCallbacks = false; }

                LogWarnOnce("mp-client-config-locked", "Blocked Blue Sky Mod config edit: only the Host can modify gameplay values in multiplayer.");
                MmpNotify("Warn", "Only the Host can edit Blue Sky settings in multiplayer.", "Nur der Host kann Blue-Sky-Einstellungen im Koop ändern.");
                UpdateModManagerPlusStatus();
                return;
            }

            RefreshLocalConfigFromPreferences();
            ApplyActiveConfigLive(allowListingPriceUpdate: true, immediateNetworkBroadcast: false);
            ScheduleDebouncedNetworkSync();
            UpdateModManagerPlusStatus();
        }

        private static void ResetBalanceConfigToDefaults()
        {
            if (IsMultiplayerClient()) return;

            _suppressConfigCallbacks = true;
            try
            {
                _prefBlueSkyBasePrice?.ResetToDefault();
                _prefBlueSkyPriceMultiplier?.ResetToDefault();
                _prefBlueSkyMixBasePrice?.ResetToDefault();
                _prefPureEphedrinePrice?.ResetToDefault();
                _prefPurityValueBonus?.ResetToDefault();
                _prefPureEphedrineStackLimit?.ResetToDefault();
                _prefLabOvenYield?.ResetToDefault();
                _prefCookTimeMinutes?.ResetToDefault();
                _prefBlueSkyAddictiveness?.ResetToDefault();
                _prefPlayerSpeedMultiplier?.ResetToDefault();
                _prefPlayerFovBoost?.ResetToDefault();
                _prefPlayerCameraShake?.ResetToDefault();
                _prefPlayerVisualIntensity?.ResetToDefault();
                _prefNpcSpeedMultiplier?.ResetToDefault();
                _prefsCategory?.SaveToFile(false);
            }
            finally
            {
                _suppressConfigCallbacks = false;
            }

            RefreshLocalConfigFromPreferences();
            ApplyActiveConfigLive(allowListingPriceUpdate: true, immediateNetworkBroadcast: true);
            SyncLobbyConfig();
            UpdateModManagerPlusStatus();
            MmpNotify("Ok", "Blue Sky balance settings reset to defaults.", "Blue-Sky-Einstellungen auf Standardwerte zurückgesetzt.");
        }

        private static bool IsMultiplayerClient()
        {
            if (_joiningAsClient) return true;
            try
            {
                if (NetworkSingleton<ProductManager>.InstanceExists)
                {
                    var pm = NetworkSingleton<ProductManager>.Instance;
                    // Running our own server always means host/SP, even while sitting in a friend's lobby.
                    if (pm != null && pm.IsServerInitialized) return false;
                    if (pm != null && pm.IsClientInitialized) return true;
                }

                if (PersistentSingleton<Lobby>.InstanceExists)
                {
                    var lobby = PersistentSingleton<Lobby>.Instance;
                    if (lobby != null && lobby.IsInLobby && !lobby.IsHost)
                        return true;
                }
            }
            catch { }
            return false;
        }

        private static bool IsHostOrSinglePlayer() => !IsMultiplayerClient();

        // Applies ActiveConfig immediately to all live item definitions, recipes, shops,
        // Products App UI, derived Blue Sky mixes, and any active local player effects.
        private static void ApplyActiveConfigLive(bool allowListingPriceUpdate, bool immediateNetworkBroadcast = true)
        {
            if (_suppressInjectionThisLoad) return;

            var cfg = ActiveConfig;
            float newBlueSkyMarket = cfg.EffectiveBlueSkyPrice;
            float newMixBase       = cfg.EffectiveMixBasePrice;

            try
            {
                // 1. Custom '99.1% Pure' effect metadata
                if (_blueSkyEffect != null)
                {
                    _blueSkyEffect.AddBaseValueMultiple = cfg.PurityValueBonus;
                    _blueSkyEffect.Addictiveness        = cfg.BlueSkyAddictiveness;
                }

                // 2. Blue Sky Meth product & derived mixes
                if (BlueSky != null)
                {
                    BlueSky.BasePrice         = newBlueSkyMarket;
                    BlueSky.MarketValue       = newBlueSkyMarket;
                    BlueSky.BaseAddictiveness = cfg.BlueSkyAddictiveness;

                    if (NetworkSingleton<ProductManager>.InstanceExists)
                    {
                        var pm = NetworkSingleton<ProductManager>.Instance;
                        if (pm != null)
                        {
                            var prices = pm._productPrices;
                            bool canSyncPrices = allowListingPriceUpdate && IsHostOrSinglePlayer() && prices != null
                                && _savedPricesLoaded;
                            var prevCfg = _askingPriceConfig;

                            // Keep Blue Sky asking price synced with MarketValue if the player hasn't
                            // set a separate manual price in the Products App (Host / SP only).
                            if (canSyncPrices)
                            {
                                AddToProductLists(pm, BlueSky);
                                SyncAskingPrice(pm, BlueSky, prevCfg.EffectiveBlueSkyPrice, newBlueSkyMarket, immediateNetworkBroadcast);
                            }

                            // Recalculate MarketValue on all custom mixes carrying the '99.1% Pure' effect.
                            var allProducts = pm.AllProducts;
                            if (allProducts != null)
                            {
                                for (int i = 0; i < allProducts.Count; i++)
                                {
                                    var prod = allProducts[i];
                                    if (prod == null || prod == BlueSky || !HasBlueSkyEffectOnProduct(prod)) continue;

                                    // The purity bonus is part of a mix's value, so its old value needs the old bonus.
                                    float prevMixMarket = 0f;
                                    if (canSyncPrices && _blueSkyEffect != null)
                                    {
                                        _blueSkyEffect.AddBaseValueMultiple = prevCfg.PurityValueBonus;
                                        prevMixMarket = ProductManager.CalculateProductValue(prod, prevCfg.EffectiveMixBasePrice);
                                        _blueSkyEffect.AddBaseValueMultiple = cfg.PurityValueBonus;
                                    }

                                    prod.BasePrice         = newMixBase;
                                    prod.BaseAddictiveness = cfg.BlueSkyAddictiveness;
                                    float updatedMixMarket = ProductManager.CalculateProductValue(prod, newMixBase);
                                    prod.MarketValue       = updatedMixMarket;

                                    if (canSyncPrices)
                                        SyncAskingPrice(pm, prod, prevMixMarket, updatedMixMarket, immediateNetworkBroadcast);
                                }
                            }

                            if (canSyncPrices) _askingPriceConfig = cfg;
                        }
                    }

                    RefreshProductsAppDetailIfViewingBlueSky();
                }

                // 3. Pure Ephedrine price, stack limit, and live shop / Delivery App labels
                if (PristinePseudo != null)
                {
                    PristinePseudo.BasePurchasePrice = cfg.PureEphedrinePrice;
                    PristinePseudo.StackLimit        = cfg.PureEphedrineStackLimit;
                    ApplyPureEphedrineRankGate(cfg.InstantUnlock);
                    RefreshShopPriceLabelsLive(cfg.PureEphedrinePrice);
                }

                // 4. Lab Oven yield on the custom Liquid Meth (Blue) prefab
                if (_customLiquidPrefab != null)
                {
                    var cookable = _customLiquidPrefab.GetComponentInChildren<CookableModule>(true);
                    if (cookable != null)
                        cookable.ProductQuantity = cfg.LabOvenYield;
                }

                // 5. Chemistry Station cook duration & live recipe card refresh
                if (_labRecipe != null)
                {
                    _labRecipe.CookTime_Mins = cfg.CookTimeMinutes;
                    if (Singleton<ChemistryStationInterface>.InstanceExists)
                    {
                        var canvas = Singleton<ChemistryStationInterface>.Instance;
                        var entries = canvas?.recipeEntries;
                        if (entries != null)
                            FindEntryByRecipeName(entries, _labRecipe.name)?.AssignRecipe(_labRecipe);
                    }
                }

                // 6. Live update local player's active Blue Sky effects if currently high
                if (_localPlayerHighOnBlueSky)
                    ApplyLocalPlayerBlueSkyOverrides(triggerShake: false);
            }
            catch (Exception ex)
            {
                LogWarnOnce("config-apply-live", $"Applying live Blue Sky config failed: {ex.Message}");
            }
        }

        private static void SyncAskingPrice(ProductManager pm, ProductDefinition prod, float oldMarket, float newMarket, bool broadcastNow)
        {
            var prices = pm._productPrices;
            if (!prices.ContainsKey(prod) ||
                !BlueSkyConfigValues.FollowsMarket(prices[prod], oldMarket, newMarket, out float asking))
                return;

            prices[prod] = asking;
            if (broadcastNow)
                pm.SendPrice(prod.ID, asking);
            else
                _pendingListingPrices[prod.ID] = asking;
        }

        // Saves without the file (new, or last saved by an older mod version) are treated as matched to the defaults.
        private static void ReadAskingPriceConfig(string saveFolder)
        {
            _askingPriceConfig = BlueSkyConfigValues.Defaults;
            if (string.IsNullOrEmpty(saveFolder)) return;
            string path = Path.Combine(saveFolder, BlueSkySaveCleaner.SavedSettingsFileName);
            try
            {
                if (File.Exists(path) && BlueSkyConfigValues.TryParse(File.ReadAllText(path), out var saved))
                    _askingPriceConfig = saved;
            }
            catch (Exception ex)
            {
                LogWarn($"Could not read '{path}': {ex.Message}");
            }
        }

        // The game deletes unknown files from the save folder while saving, so this runs after every save.
        private static void OnGameSaved()
        {
            if (_suppressInjectionThisLoad || !IsHostOrSinglePlayer()) return;
            try
            {
                var lm = Singleton<LoadManager>.Instance;
                string folder = lm?.ActiveSaveInfo?.SavePath;
                if (string.IsNullOrEmpty(folder)) folder = lm?.LoadedGameFolderPath;
                if (string.IsNullOrEmpty(folder) || IsProtectedGamePath(folder) || !Directory.Exists(folder)) return;
                File.WriteAllText(Path.Combine(folder, BlueSkySaveCleaner.SavedSettingsFileName), _askingPriceConfig.Serialize());
            }
            catch (Exception ex)
            {
                LogWarnOnce("save-settings", $"Could not store Blue Sky settings with the save: {ex.Message}");
            }
        }

        private static bool HasBlueSkyEffectOnProduct(ProductDefinition prod)
        {
            var props = prod?.Properties;
            if (props == null) return false;
            for (int i = 0; i < props.Count; i++)
            {
                var e = props[i];
                if (e != null && string.Equals(e.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void RefreshProductsAppDetailIfViewingBlueSky()
        {
            try
            {
                if (!PlayerSingleton<ProductManagerApp>.InstanceExists) return;
                var app = PlayerSingleton<ProductManagerApp>.Instance;
                var panel = app?.DetailPanel;
                var active = panel?.ActiveProduct;
                if (active != null && (active == BlueSky || HasBlueSkyEffectOnProduct(active)))
                    panel.SetActiveProduct(active);
            }
            catch { }
        }

        private static void RefreshShopPriceLabelsLive(float newPrice)
        {
            string formatted;
            try { formatted = MoneyManager.FormatAmount(newPrice, false, false); }
            catch { formatted = $"${Mathf.RoundToInt(newPrice)}"; }

            // In-person shops (e.g. Shirley)
            try
            {
                var allShops = ShopInterface.AllShops;
                if (allShops != null)
                {
                    for (int i = 0; i < allShops.Count; i++)
                    {
                        var uiList = allShops[i]?.listingUI;
                        if (uiList == null) continue;
                        for (int j = 0; j < uiList.Count; j++)
                        {
                            var ui = uiList[j];
                            if (ui?.Listing?.Item != null &&
                                string.Equals(ui.Listing.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase) &&
                                ui.PriceLabel != null)
                            {
                                ui.PriceLabel.text = formatted;
                            }
                        }
                    }
                }
            }
            catch { }

            // Delivery App shops
            try
            {
                if (PlayerSingleton<DeliveryApp>.InstanceExists)
                {
                    var deliveryShops = PlayerSingleton<DeliveryApp>.Instance?.deliveryShops;
                    if (deliveryShops != null)
                    {
                        for (int i = 0; i < deliveryShops.Count; i++)
                        {
                            var entries = deliveryShops[i]?.listingEntries;
                            if (entries == null) continue;
                            for (int j = 0; j < entries.Count; j++)
                            {
                                var entry = entries[j];
                                    if (entry?.MatchingListing?.Item != null &&
                                        string.Equals(entry.MatchingListing.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase) &&
                                        entry.ItemPriceLabel != null)
                                    {
                                        entry.ItemPriceLabel.text = formatted;
                                        deliveryShops[i].RefreshCart();
                                        deliveryShops[i].RefreshOrderButton();
                                    }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // =====================================================================
        // Native Steam Lobby Multiplayer Config Sync (Zero External Dependencies)
        // =====================================================================

        // The game never assigns Lobby.LobbyID (always 0), so read the ID from the Steam service itself.
        private static ulong GetSteamLobbyId(out bool isHost)
        {
            isHost = false;
            if (!PersistentSingleton<Lobby>.InstanceExists) return 0;
            var lobby = PersistentSingleton<Lobby>.Instance;
            if (lobby == null || !lobby.IsInLobby) return 0;
            isHost = lobby.IsHost;
            var steam = lobby._lobbyService?.TryCast<SteamLobbyService>();
            return steam != null ? steam._lobbyID : 0;
        }

        // Clients must not buy Pure Ephedrine until the host proves it runs this mod and sends its price.
        private static bool AwaitingHostConfig =>
            !_hostSyncedConfig.HasValue && IsMultiplayerClient() && GetSteamLobbyId(out _) != 0;

        private static void ScheduleDebouncedNetworkSync()
        {
            if (_networkSyncDebounceToken != null)
                MelonCoroutines.Stop(_networkSyncDebounceToken);
            _networkSyncDebounceToken = MelonCoroutines.Start(DebouncedNetworkSyncRoutine());
        }

        private static IEnumerator DebouncedNetworkSyncRoutine()
        {
            try
            {
                yield return _networkSyncDebounceWait;
                FlushPendingNetworkSync();
            }
            finally
            {
                _networkSyncDebounceToken = null;
            }
        }

        private static void FlushPendingNetworkSync()
        {
            if (_suppressInjectionThisLoad || !IsHostOrSinglePlayer())
            {
                _pendingListingPrices.Clear();
                return;
            }

            try
            {
                if (_pendingListingPrices.Count > 0 && NetworkSingleton<ProductManager>.InstanceExists)
                {
                    var pm = NetworkSingleton<ProductManager>.Instance;
                    if (pm != null)
                    {
                        foreach (var kv in _pendingListingPrices)
                            pm.SendPrice(kv.Key, kv.Value);
                    }
                }
            }
            catch (Exception ex)
            {
                LogWarnOnce("config-send-price", $"Syncing Blue Sky listing prices failed: {ex.Message}");
            }
            finally
            {
                _pendingListingPrices.Clear();
            }

            SyncLobbyConfig();
        }

        // Runs for the whole session so lobbies created, joined or left at any point are picked up.
        private static IEnumerator LobbyConfigSyncRoutine()
        {
            while (true)
            {
                SyncLobbyConfig();
                yield return _lobbyPollWait;
            }
        }

        // Host publishes, clients pull. Steam only lets the lobby owner write lobby data,
        // so clients cannot change the shared values.
        private static void SyncLobbyConfig()
        {
            try
            {
                ulong lobbyId = GetSteamLobbyId(out bool isHost);
                if (lobbyId != _syncedLobbyId)
                {
                    _syncedLobbyId = lobbyId;
                    _lastPublishedLobbyPayload = null;
                    _lastReceivedLobbyPayload  = null;
                    _versionMismatchPolls.Clear();
                    UpdateModManagerPlusStatus();
                }
                if (lobbyId == 0) return;

                if (!isHost)
                    PullHostConfigFromLobby(lobbyId);
                else if (!IsMultiplayerClient()) // lobby ownership can pass to a client while the host is leaving
                    PublishConfigToLobby(lobbyId);

                SyncPlayerVersions(lobbyId, isHost);
            }
            catch (Exception ex)
            {
                LogWarnOnce("lobby-sync", $"Steam Lobby config sync failed: {ex.Message}");
            }
        }

        // Every player reports their mod version; the host is told about players without the same one.
        private static void SyncPlayerVersions(ulong lobbyId, bool isHost)
        {
            var lobby = new CSteamID(lobbyId);
            var self = SteamUser.GetSteamID();
            if (SteamMatchmaking.GetLobbyMemberData(lobby, self, LobbyVersionKey) != ModVersion)
                SteamMatchmaking.SetLobbyMemberData(lobby, LobbyVersionKey, ModVersion);

            if (!isHost || _suppressInjectionThisLoad || IsMultiplayerClient() ||
                Singleton<LoadManager>.Instance?.IsGameLoaded != true)
                return;

            int members = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < members; i++)
            {
                var member = SteamMatchmaking.GetLobbyMemberByIndex(lobby, i);
                if (member.m_SteamID == self.m_SteamID) continue;
                CheckPlayerVersion(member.m_SteamID,
                    SteamMatchmaking.GetLobbyMemberData(lobby, member, LobbyVersionKey),
                    SteamFriends.GetFriendPersonaName(member));
            }
        }

        private static void CheckPlayerVersion(ulong playerId, string version, string playerName)
        {
            if (version == ModVersion)
            {
                _versionMismatchPolls.Remove(playerId);
                return;
            }

            _versionMismatchPolls.TryGetValue(playerId, out int polls);
            _versionMismatchPolls[playerId] = ++polls;
            if (polls != VersionWarnPolls) return; // warn once per player and lobby

            LogWarn($"{playerName} has {(string.IsNullOrEmpty(version) ? "no Blue Sky Mod (or v1.9.6 or older)" : $"Blue Sky Mod v{version}")} — every player needs v{ModVersion}, otherwise Blue Sky items are missing or look wrong for them.");
            ShowInGameNotice(string.Format(_activeStrings.MissingModTemplate, playerName, ModVersion));
        }

        // Uses the hint box because the game's small notifications cut off after ~20 characters.
        private static void ShowInGameNotice(string text)
        {
            try
            {
                if (Singleton<HintDisplay>.InstanceExists)
                    Singleton<HintDisplay>.Instance.ShowHint(text, 12f);
            }
            catch (Exception ex)
            {
                LogWarnOnce("in-game-notice", $"Could not show an in-game notice: {ex.Message}");
            }
        }

        private static void CancelPendingNetworkSync()
        {
            if (_networkSyncDebounceToken != null)
            {
                MelonCoroutines.Stop(_networkSyncDebounceToken);
                _networkSyncDebounceToken = null;
            }
            _pendingListingPrices.Clear();
        }

        private static void ClearHostConfig()
        {
            _lastReceivedLobbyPayload = null;
            if (!_hostSyncedConfig.HasValue) return;
            _hostSyncedConfig = null;
            ApplyActiveConfigLive(allowListingPriceUpdate: false);
        }

        private static void PublishConfigToLobby(ulong lobbyId)
        {
            // An empty payload tells clients the mod is inactive on this host (uninstall mode).
            string payload = _suppressInjectionThisLoad ? string.Empty : _localConfig.Serialize();
            if (string.Equals(payload, _lastPublishedLobbyPayload, StringComparison.Ordinal)) return;

            if (!SteamMatchmaking.SetLobbyData(new CSteamID(lobbyId), LobbyConfigKey, payload)) return;
            _lastPublishedLobbyPayload = payload;
            LogMsg("Published Blue Sky Mod gameplay config to co-op lobby.");
            UpdateModManagerPlusStatus();
        }

        private static void PullHostConfigFromLobby(ulong lobbyId)
        {
            string payload = SteamMatchmaking.GetLobbyData(new CSteamID(lobbyId), LobbyConfigKey);
            if (string.IsNullOrEmpty(payload) ||
                string.Equals(payload, _lastReceivedLobbyPayload, StringComparison.Ordinal))
                return;

            if (!BlueSkyConfigValues.TryParse(payload, out var parsed))
            {
                LogWarnOnce("lobby-sync-parse", "Host runs an incompatible Blue Sky Mod version — install the same version on every player.");
                return;
            }

            _lastReceivedLobbyPayload = payload;
            bool firstSync = !_hostSyncedConfig.HasValue;
            _hostSyncedConfig = parsed;
            ApplyActiveConfigLive(allowListingPriceUpdate: false);
            if (firstSync && _postLoadToken == null && Singleton<LoadManager>.Instance?.IsGameLoaded == true)
                StartShopInjection();
            UpdateModManagerPlusStatus();

            LogMsg(firstSync
                ? "Synced Blue Sky Mod gameplay config from multiplayer Host."
                : "Updated Blue Sky Mod gameplay config live from multiplayer Host.");
        }

        private static string GetMmpConfigSyncStatusText()
        {
            try
            {
                var lm = Singleton<LoadManager>.Instance;
                if (lm == null || !lm.IsGameLoaded) return "Local (Main Menu)";

                if (PersistentSingleton<Lobby>.InstanceExists)
                {
                    var lobby = PersistentSingleton<Lobby>.Instance;
                    if (lobby != null && lobby.IsInLobby)
                    {
                        if (lobby.IsHost)
                            return string.IsNullOrEmpty(_lastPublishedLobbyPayload) ? "Host (Local)" : "Host (Synced to Lobby)";
                        return _hostSyncedConfig.HasValue ? "Client (Synced from Host)" : "Client (Waiting for Host, Locked)";
                    }
                }
                return IsMultiplayerClient() ? "Client (Host Defaults, Locked)" : "Singleplayer (Local)";
            }
            catch { return "Local"; }
        }
    }
}
