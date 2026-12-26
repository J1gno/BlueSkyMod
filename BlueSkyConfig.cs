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
//   - The Lobby Host publishes active gameplay config to Schedule I's native
//     Steam Lobby metadata (`SteamMatchmaking.SetLobbyData("blueskymod_cfg", ...)`).
//   - Joined multiplayer clients pull and apply the Host's config in memory
//     without overwriting their local `MelonPreferences.cfg`, and automatically
//     revert to local config when returning to the Main Menu / Singleplayer.
// ============================================================================

using System;
using System.Collections;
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
        private static float _lastAppliedBlueSkyMarketValue = BlueSkyConfigValues.DefaultBlueSkyBasePrice;
        private static bool _localPlayerHighOnBlueSky;
        private static bool _suppressConfigCallbacks;

        private static object _lobbySyncToken;
        private static object _networkSyncDebounceToken;
        private static string _lastPublishedLobbyPayload;
        private static string _lastReceivedLobbyPayload;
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
                "Number of Blue Sky Meth crystals produced per Lab Oven batch.",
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
                NpcSpeedMultiplier      = _prefNpcSpeedMultiplier?.Value      ?? BlueSkyConfigValues.DefaultNpcSpeedMultiplier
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
            PublishConfigToLobbyIfHost();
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
                    if (pm != null && pm.IsClientInitialized && !pm.IsServerInitialized)
                        return true;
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
                    float prevMarket = _lastAppliedBlueSkyMarketValue;
                    BlueSky.BasePrice         = newBlueSkyMarket;
                    BlueSky.MarketValue       = newBlueSkyMarket;
                    BlueSky.BaseAddictiveness = cfg.BlueSkyAddictiveness;
                    _lastAppliedBlueSkyMarketValue = newBlueSkyMarket;

                    if (NetworkSingleton<ProductManager>.InstanceExists)
                    {
                        var pm = NetworkSingleton<ProductManager>.Instance;
                        if (pm != null)
                        {
                            var prices = pm._productPrices;
                            bool canSyncPrices = allowListingPriceUpdate && IsHostOrSinglePlayer() && prices != null;

                            // Keep Blue Sky asking price synced with MarketValue if the player hasn't
                            // set a separate manual price in the Products App (Host / SP only).
                            if (canSyncPrices)
                            {
                                if (!prices.ContainsKey(BlueSky))
                                {
                                    prices.Add(BlueSky, newBlueSkyMarket);
                                }
                                else if (Mathf.Abs(prices[BlueSky] - prevMarket) < 0.5f &&
                                         Mathf.Abs(prices[BlueSky] - newBlueSkyMarket) >= 0.5f)
                                {
                                    prices[BlueSky] = newBlueSkyMarket;
                                    if (immediateNetworkBroadcast)
                                        pm.SendPrice(BlueSky.ID, newBlueSkyMarket);
                                    else
                                        _pendingListingPrices[BlueSky.ID] = newBlueSkyMarket;
                                }
                            }

                            // Recalculate MarketValue on all custom mixes carrying the '99.1% Pure' effect.
                            var allProducts = pm.AllProducts;
                            if (allProducts != null)
                            {
                                for (int i = 0; i < allProducts.Count; i++)
                                {
                                    var prod = allProducts[i];
                                    if (prod == null || prod == BlueSky || !HasBlueSkyEffectOnProduct(prod)) continue;
                                    float prevMixMarket = prod.MarketValue;
                                    prod.BasePrice         = newMixBase;
                                    prod.BaseAddictiveness = cfg.BlueSkyAddictiveness;
                                    float updatedMixMarket = ProductManager.CalculateProductValue(prod, newMixBase);
                                    prod.MarketValue       = updatedMixMarket;

                                    if (canSyncPrices && prices.ContainsKey(prod) &&
                                        Mathf.Abs(prices[prod] - prevMixMarket) < 0.5f &&
                                        Mathf.Abs(prices[prod] - updatedMixMarket) >= 0.5f)
                                    {
                                        prices[prod] = updatedMixMarket;
                                        if (immediateNetworkBroadcast)
                                            pm.SendPrice(prod.ID, updatedMixMarket);
                                        else
                                            _pendingListingPrices[prod.ID] = updatedMixMarket;
                                    }
                                }
                            }
                        }
                    }

                    RefreshProductsAppDetailIfViewingBlueSky();
                }

                // 3. Pure Ephedrine price, stack limit, and live shop / Delivery App labels
                if (PristinePseudo != null)
                {
                    PristinePseudo.BasePurchasePrice = cfg.PureEphedrinePrice;
                    PristinePseudo.StackLimit        = cfg.PureEphedrineStackLimit;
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

        // Note: __instance + Pointer identity check prevents IL2CPP folded-code misfires
        // (e.g. Lobby.CreateLobbySuccess sharing native code with PoolManager) even without Polyfill.
        public static class Lobby_CreateLobbySuccess_Patch
        {
            public static void Postfix(Lobby __instance)
            {
                if (__instance == null || !PersistentSingleton<Lobby>.InstanceExists) return;
                try
                {
                    var lobby = PersistentSingleton<Lobby>.Instance;
                    if (lobby == null || __instance.Pointer != lobby.Pointer) return;

                    _joiningAsClient = false;
                    _hostSyncedConfig = null;
                    PublishConfigToLobbyIfHost(force: true);
                    UpdateModManagerPlusStatus();
                }
                catch { }
            }
        }

        public static class Lobby_LeaveLobby_Patch
        {
            public static void Postfix(Lobby __instance)
            {
                if (__instance == null || !PersistentSingleton<Lobby>.InstanceExists) return;
                try
                {
                    var lobby = PersistentSingleton<Lobby>.Instance;
                    if (lobby == null || __instance.Pointer != lobby.Pointer) return;

                    _joiningAsClient = false;
                    StopLobbyConfigSync();
                    UpdateModManagerPlusStatus();
                }
                catch { }
            }
        }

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

            PublishConfigToLobbyIfHost();
        }

        private static void StartLobbyConfigSync()
        {
            StopLobbyConfigSync();

            try
            {
                if (!PersistentSingleton<Lobby>.InstanceExists) return;
                var lobby = PersistentSingleton<Lobby>.Instance;
                if (lobby == null || !lobby.IsInLobby || lobby.LobbyID == 0) return;

                if (lobby.IsHost)
                {
                    _hostSyncedConfig = null;
                    PublishConfigToLobbyIfHost(force: true);
                }
                else
                {
                    PullHostConfigFromLobby();
                    _lobbySyncToken = MelonCoroutines.Start(ClientLobbyConfigPollRoutine());
                }
            }
            catch (Exception ex)
            {
                LogWarnOnce("lobby-sync-start", $"Starting Steam Lobby config sync failed: {ex.Message}");
            }
        }

        private static void StopLobbyConfigSync()
        {
            if (_lobbySyncToken != null)
            {
                MelonCoroutines.Stop(_lobbySyncToken);
                _lobbySyncToken = null;
            }
            if (_networkSyncDebounceToken != null)
            {
                MelonCoroutines.Stop(_networkSyncDebounceToken);
                _networkSyncDebounceToken = null;
            }
            _pendingListingPrices.Clear();
            _lastPublishedLobbyPayload = null;
            _lastReceivedLobbyPayload  = null;
            if (_hostSyncedConfig.HasValue)
            {
                _hostSyncedConfig = null;
                ApplyActiveConfigLive(allowListingPriceUpdate: false);
            }
        }

        private static void PublishConfigToLobbyIfHost(bool force = false)
        {
            try
            {
                if (!PersistentSingleton<Lobby>.InstanceExists) return;
                var lobby = PersistentSingleton<Lobby>.Instance;
                if (lobby == null || !lobby.IsInLobby || !lobby.IsHost || lobby.LobbyID == 0) return;

                string payload = _localConfig.Serialize();
                if (!force && string.Equals(payload, _lastPublishedLobbyPayload, StringComparison.Ordinal))
                    return;

                var steamId = new CSteamID(lobby.LobbyID);
                if (SteamMatchmaking.SetLobbyData(steamId, LobbyConfigKey, payload))
                    _lastPublishedLobbyPayload = payload;
            }
            catch (Exception ex)
            {
                LogWarnOnce("lobby-sync-publish", $"Publishing Blue Sky config to Steam Lobby failed: {ex.Message}");
            }
        }

        private static void PullHostConfigFromLobby()
        {
            try
            {
                if (!PersistentSingleton<Lobby>.InstanceExists) return;
                var lobby = PersistentSingleton<Lobby>.Instance;
                if (lobby == null || !lobby.IsInLobby || lobby.IsHost || lobby.LobbyID == 0) return;

                string payload = SteamMatchmaking.GetLobbyData(new CSteamID(lobby.LobbyID), LobbyConfigKey);
                if (string.IsNullOrEmpty(payload) ||
                    string.Equals(payload, _lastReceivedLobbyPayload, StringComparison.Ordinal))
                    return;

                if (!BlueSkyConfigValues.TryParse(payload, out var parsed))
                {
                    LogWarnOnce("lobby-sync-parse", "Ignored malformed Blue Sky config payload from Steam Lobby.");
                    return;
                }

                _lastReceivedLobbyPayload = payload;
                bool firstSync = !_hostSyncedConfig.HasValue;
                _hostSyncedConfig = parsed;
                ApplyActiveConfigLive(allowListingPriceUpdate: false);
                UpdateModManagerPlusStatus();

                LogMsg(firstSync
                    ? "Synced Blue Sky Mod gameplay config from multiplayer Host."
                    : "Updated Blue Sky Mod gameplay config live from multiplayer Host.");
            }
            catch (Exception ex)
            {
                LogWarnOnce("lobby-sync-pull", $"Reading Blue Sky config from Steam Lobby failed: {ex.Message}");
            }
        }

        private static IEnumerator ClientLobbyConfigPollRoutine()
        {
            try
            {
                while (true)
                {
                    yield return _lobbyPollWait;

                    if (!PersistentSingleton<Lobby>.InstanceExists) break;
                    var lobby = PersistentSingleton<Lobby>.Instance;
                    if (lobby == null || !lobby.IsInLobby || lobby.IsHost) break;

                    PullHostConfigFromLobby();
                }
            }
            finally
            {
                _lobbySyncToken = null;
            }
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
                        return _hostSyncedConfig.HasValue ? "Client (Synced from Host)" : "Client (Host Defaults, Locked)";
                    }
                }
                return IsMultiplayerClient() ? "Client (Host Defaults, Locked)" : "Singleplayer (Local)";
            }
            catch { return "Local"; }
        }
    }
}
