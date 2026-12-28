// ============================================================================
// ItemDefinitions.cs — Custom Items, Pricing, '99.1% Pure' Effect, Recipes & Shops
// ============================================================================
// Primary customization file for gameplay balance:
//   - Pricing, addictiveness & NPC speed constants (top of class)
//   - Pure Ephedrine item stats, stack size, quality & unlock rank (`CreatePristinePseudo`)
//   - Liquid Meth (Blue) & Lab Oven yield (`CreateLiquidBlue`)
//   - Blue Sky Meth base product (`CreateBlueSky`)
//   - '99.1% Pure' custom effect metadata (`GetOrCreateBlueSkyEffect`)
//   - Player & NPC visual/movement/post-processing effects (`ApplyBlueSkyToNativePlayer/Npc`)
//   - Chemistry Station recipe ingredients & cook time (`CreateAndRegisterRecipes`)
//   - Supplier / Shop listing injection (`TryInjectPristinePseudoIntoShops`)
// ============================================================================

using System;
using System.Collections;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

using Il2CppScheduleOne;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.Effects.MixMaps;
using Il2CppScheduleOne.FX;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Framework;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.StationFramework;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.Tools;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Delivery;
using Il2CppScheduleOne.UI.Shop;
using Il2CppScheduleOne.UI.Stations;
using Il2CppScheduleOne.VoiceOver;
using Il2CppSystem.Collections.Generic;
using UnityEngine.Events;
using S1Avatar = Il2CppScheduleOne.AvatarFramework.Avatar;
using S1Npc = Il2CppScheduleOne.NPCs.NPC;

namespace BlueSkyMod
{
    public partial class Main
    {
        // Active gameplay balance values come from `ActiveConfig` in BlueSkyConfig.cs
        // (editable live via MelonPreferences / ModManagerPlus / Phone App & synced from Host in co-op).

        // Active localized display strings (updated automatically when Schedule I changes locale).
        private static BlueSkyStrings _activeStrings = BlueSkyLocalization.English;

        private static void RefreshActiveLocale(Locale overrideLocale = null)
        {
            try
            {
                Locale active = overrideLocale;
                if (active == null)
                    active = LocalizationSettings.SelectedLocale;

                string localeKey = null;
                if (active != null)
                {
                    localeKey = active.Identifier.Code;
                    if (string.IsNullOrWhiteSpace(localeKey))
                        localeKey = active.LocaleName;
                    if (string.IsNullOrWhiteSpace(localeKey))
                        localeKey = active.name;
                }

                BlueSkyStrings resolved = BlueSkyLocalization.Resolve(localeKey);
                if (resolved != _activeStrings)
                {
                    _activeStrings = resolved;
                    ApplyLocalizedTextToDefinitions();
                }
            }
            catch
            {
                // LocalizationSettings may not be initialized yet at very early startup; English fallback stays active.
            }
        }

        private static void ApplyLocalizedTextToDefinitions()
        {
            var s = _activeStrings;
            try
            {
                if (PristinePseudo != null)
                {
                    PristinePseudo._legacyName        = s.PristinePseudoName;
                    PristinePseudo._legacyDescription = s.PristinePseudoDescription;
                }
                if (LiquidBlue != null)
                {
                    LiquidBlue._legacyName = s.LiquidBlueName;
                }
                if (BlueSky != null)
                {
                    BlueSky._legacyName  = s.BlueSkyName;
                    BlueSky._productName = s.BlueSkyName;
                }
                if (_blueSkyEffect != null)
                {
                    _blueSkyEffect._name       = s.BlueSkyEffectName;
                    _blueSkyEffect.Description = s.BlueSkyEffectDescription;
                }
                if (_labRecipe != null)
                {
                    var title = _labRecipe._recipeTitle ?? new LocalizableString();
                    title.SetNonLocalizedString(s.LabRecipeTitle);
                    title.SetMode(LocalizableString.EMode.NonLocalized);
                    _labRecipe._recipeTitle = title;

                    if (Singleton<ChemistryStationInterface>.InstanceExists)
                    {
                        var canvas = Singleton<ChemistryStationInterface>.Instance;
                        var entries = canvas?.recipeEntries;
                        if (entries != null)
                            FindEntryByRecipeName(entries, _labRecipe.name)?.AssignRecipe(_labRecipe);
                    }
                }
                if (BlueSky != null && NetworkSingleton<ProductManager>.InstanceExists)
                {
                    var pmNames = NetworkSingleton<ProductManager>.Instance?._productNames;
                    if (pmNames != null && !pmNames.Contains(s.BlueSkyName))
                        pmNames.Add(s.BlueSkyName);
                }
                if (PristinePseudo != null && ShopInterface.AllShops != null)
                {
                    var allShops = ShopInterface.AllShops;
                    for (int i = 0; i < allShops.Count; i++)
                    {
                        var listing = allShops[i]?.GetListing(BlueSkyIds.PristinePseudo);
                        if (listing != null)
                            listing.name = s.PristinePseudoName;
                    }
                }
            }
            catch (Exception ex)
            {
                LogWarnOnce("locale-apply", $"Updating localized Blue Sky strings failed: {ex.Message}");
            }
        }

        public static class LocalizationSettings_LocaleChanged_Patch
        {
            public static void Postfix(Locale __0)
            {
                RefreshActiveLocale(__0);
            }
        }

        // Tracks NPCs currently under Blue Sky effects so sequential consumption cleans up cleanly.
        private static readonly System.Collections.Generic.HashSet<int> _blueSkyAffectedNpcIds =
            new System.Collections.Generic.HashSet<int>();

        private static int _effectRegisteredProductManagerId;
        private static int _unlockableAddedForLevelManagerId;
        private static readonly System.Collections.Generic.List<SupplierNPCData> _modifiedSupplierDatas =
            new System.Collections.Generic.List<SupplierNPCData>();

        public static class Registry_Awake_Patch
        {
            public static void Postfix(Registry __instance)
            {
                if (_suppressInjectionThisLoad || _definitionsReady || __instance == null) return;
                try
                {
                    if (!CoreSystemsReady()) return;
                    EnsureCoreDefinitionsCreated(false);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("registry-awake-init", $"Early Registry definition setup failed: {ex.Message}");
                }
            }
        }

        public static class ProductManager_Awake_Patch
        {
            public static void Postfix(ProductManager __instance)
            {
                if (_suppressInjectionThisLoad || __instance == null) return;
                try
                {
                    EnsureBlueSkyEffectInProductManager(GetOrCreateBlueSkyEffect(), __instance);

                    if (_definitionsReady || __instance.DefaultMeth == null) return;
                    if (Singleton<Registry>.Instance == null || Registry.GetItem(BlueSkyIds.VanillaPseudo) == null) return;
                    EnsureCoreDefinitionsCreated(false);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pm-awake-init", $"Early ProductManager definition setup failed: {ex.Message}");
                }
            }
        }

        // Vanilla CheckDiscovery only unlocks hardcoded "meth"/"cocaine"/"shroom" and gates "meth" on
        // MethDiscovered (any Methamphetamine in DiscoveredProducts). Discover Blue Sky explicitly when
        // produced/held without unlocking vanilla meth, and keep vanilla meth discoverable afterwards.
        public static class ProductManager_CheckDiscovery_Patch
        {
            public static bool Prefix(ItemInstance __0)
            {
                if (_suppressInjectionThisLoad || __0 == null) return true;
                try
                {
                    if (!NetworkSingleton<ProductManager>.InstanceExists) return true;
                    var pm = NetworkSingleton<ProductManager>.Instance;
                    if (pm == null) return true;

                    string itemId = GetItemInstanceId(__0);
                    if (string.IsNullOrEmpty(itemId)) return true;

                    if (string.Equals(itemId, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase))
                    {
                        if (BlueSky == null)
                            EnsureCoreDefinitionsCreated(false);
                        if (BlueSky != null && (ProductManager.DiscoveredProducts == null || !ProductManager.DiscoveredProducts.Contains(BlueSky)))
                        {
                            AddToProductLists(pm, BlueSky);
                            DiscoverBlueSky(pm);
                        }
                        return false;
                    }

                    if (pm.DefaultMeth != null &&
                        string.Equals(itemId, pm.DefaultMeth.ID, StringComparison.OrdinalIgnoreCase) &&
                        ProductManager.DiscoveredProducts != null &&
                        !ProductManager.DiscoveredProducts.Contains(pm.DefaultMeth))
                    {
                        pm.SetMethDiscovered();
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    LogWarnOnce("check-discovery", $"Blue Sky product discovery hook failed: {ex.Message}");
                }
                return true;
            }
        }

        // Ensures Blue Sky is registered before SetProductDiscovered resolves it on joining clients,
        // and keeps Blue Sky unlisted on first discovery on both host and clients (matches vanilla meth).
        public static class ProductManager_SetProductDiscovered_Patch
        {
            public static void Prefix(ProductManager __instance, string __1, ref bool __2)
            {
                if (_suppressInjectionThisLoad || __instance == null ||
                    !string.Equals(__1, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase))
                    return;

                try
                {
                    EnsureBlueSkyRegisteredForProductRpc(__instance);
                    __2 = false;
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pm-set-discovered", $"Preparing Blue Sky for SetProductDiscovered failed: {ex.Message}");
                }
            }
        }

        // Ensures Blue Sky is registered in Registry before replicated mix recipes resolve it on joining clients.
        public static class ProductManager_CreateMixRecipe_Patch
        {
            public static void Prefix(ProductManager __instance, string __1, string __2, string __3)
            {
                if (_suppressInjectionThisLoad || __instance == null) return;
                if (!string.Equals(__1, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(__2, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(__3, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase))
                    return;

                try
                {
                    EnsureBlueSkyRegisteredForProductRpc(__instance);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pm-create-mix-recipe", $"Preparing Blue Sky for CreateMixRecipe failed: {ex.Message}");
                }
            }
        }

        // Ensures Blue Sky is registered in Registry before host-replicated custom prices resolve it on joining clients.
        public static class ProductManager_SetPrice_Patch
        {
            public static void Prefix(ProductManager __instance, string __1)
            {
                if (_suppressInjectionThisLoad || __instance == null ||
                    !string.Equals(__1, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase))
                    return;

                try
                {
                    EnsureBlueSkyRegisteredForProductRpc(__instance);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pm-set-price", $"Preparing Blue Sky for SetPrice failed: {ex.Message}");
                }
            }
        }

        private static void EnsureBlueSkyRegisteredForProductRpc(ProductManager pm)
        {
            if (BlueSky == null || !_definitionsReady)
            {
                if (CoreSystemsReady())
                    EnsureCoreDefinitionsCreated(false);
            }
            if (BlueSky != null)
            {
                RegisterItemInRegistry(BlueSky);
                AddToProductLists(pm, BlueSky);
            }
        }

        public static class ProductManager_GetEffectsFromIDs_Patch
        {
            public static void Prefix(ProductManager __instance, List<string> __0)
            {
                if (_suppressInjectionThisLoad || ReferenceEquals(__instance, null) || ReferenceEquals(__0, null)) return;
                try
                {
                    if (_blueSkyEffectPtr != IntPtr.Zero && __instance.GetInstanceID() == _effectRegisteredProductManagerId)
                    {
                        var current = __instance._allEffects;
                        if (current != null && current.Length > 0 && current[current.Length - 1]?.Pointer == _blueSkyEffectPtr)
                            return;
                    }

                    for (int i = 0; i < __0.Count; i++)
                    {
                        if (string.Equals(__0[i], BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                        {
                            EnsureBlueSkyEffectInProductManager(GetOrCreateBlueSkyEffect(), __instance);
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pm-get-effects", $"Ensuring '99.1% Pure' in ProductManager failed: {ex.Message}");
                }
            }
        }

        public static class BaseItemDefinition_Name_Patch
        {
            public static bool Prefix(BaseItemDefinition __instance, ref string __result)
            {
                if (ReferenceEquals(__instance, null)) return true;
                IntPtr ptr = __instance.Pointer;
                if (ptr == IntPtr.Zero) return true;
                if (ptr == _pristinePseudoPtr)
                {
                    __result = _activeStrings.PristinePseudoName;
                    return false;
                }
                if (ptr == _liquidBluePtr)
                {
                    __result = _activeStrings.LiquidBlueName;
                    return false;
                }
                return true;
            }
        }

        public static class BaseItemDefinition_Description_Patch
        {
            public static bool Prefix(BaseItemDefinition __instance, ref string __result)
            {
                if (ReferenceEquals(__instance, null)) return true;
                IntPtr ptr = __instance.Pointer;
                if (ptr != IntPtr.Zero && ptr == _pristinePseudoPtr)
                {
                    __result = _activeStrings.PristinePseudoDescription;
                    return false;
                }
                return true;
            }
        }

        public static class Effect_Name_Patch
        {
            public static bool Prefix(Effect __instance, ref string __result)
            {
                if (ReferenceEquals(__instance, null)) return true;
                IntPtr ptr = __instance.Pointer;
                if (ptr != IntPtr.Zero && ptr == _blueSkyEffectPtr)
                {
                    __result = _activeStrings.BlueSkyEffectName;
                    return false;
                }
                return true;
            }
        }

        // Ensures custom mixes created from Blue Sky inherit BlueSkyMixBasePrice & addictiveness
        // before Schedule I's ProductDefinition.Initialize computes MarketValue.
        public static class ProductDefinition_Initialize_Patch
        {
            public static void Prefix(ProductDefinition __instance, string __1, List<Effect> __2)
            {
                if (_suppressInjectionThisLoad || __instance == null || __2 == null) return;
                if (string.Equals(__1, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(__instance.ID, BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase) ||
                    !TryCast(__instance, out MethDefinition _))
                    return;

                try
                {
                    for (int i = 0; i < __2.Count; i++)
                    {
                        var e = __2[i];
                        if (e != null && string.Equals(e.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                        {
                            var cfg = ActiveConfig;
                            __instance.BasePrice         = cfg.EffectiveMixBasePrice;
                            __instance.BaseAddictiveness = BlueSky != null ? BlueSky.BaseAddictiveness : cfg.BlueSkyAddictiveness;
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogWarnOnce("mix-base-price", $"Applying Blue Sky base value to mix failed: {ex.Message}");
                }
            }
        }

        public static class DeliveryShop_Initialize_Patch
        {
            public static void Prefix(DeliveryShop __instance)
            {
                if (_suppressInjectionThisLoad || __instance == null) return;
                try
                {
                    if (PristinePseudo == null && CoreSystemsReady())
                        EnsureCoreDefinitionsCreated(false);
                    if (PristinePseudo != null)
                        TryInjectPristinePseudoIntoShops(includeDeliveryShops: false, includeSuppliers: false);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("delivery-shop-init", $"Preparing Pure Ephedrine for Delivery App failed: {ex.Message}");
                }
            }
        }

        public static class Supplier_DeaddropRequested_Patch
        {
            public static void Prefix(Supplier __instance)
            {
                if (_suppressInjectionThisLoad || __instance == null) return;
                try
                {
                    if (PristinePseudo == null && CoreSystemsReady())
                        EnsureCoreDefinitionsCreated(false);
                    if (PristinePseudo != null)
                        TryInjectPristinePseudoIntoSupplierData(__instance.SupplierData);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("supplier-deaddrop-init", $"Preparing Pure Ephedrine for supplier dead-drop shop failed: {ex.Message}");
                }
            }
        }

        public static class MethDefinition_ApplyAppearanceSettings_Patch
        {
            public static void Postfix(MethDefinition __instance)
            {
                if (_suppressInjectionThisLoad || __instance == null || _pendingAvatarEquips.Count == 0) return;
                try
                {
                    if (!string.IsNullOrEmpty(__instance.ID) && __instance.CrystalMaterial != null)
                        FlushPendingAvatarEquips(__instance);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("pending-mix-visual", $"Re-applying replicated Blue Sky mix visuals failed: {ex.Message}");
                }
            }
        }

        private static void EnsureCoreDefinitionsCreated(bool logMissingIcons = true)
        {
            RefreshActiveLocale();
            var pm = NetworkSingleton<ProductManager>.Instance;
            if (pm == null || pm.DefaultMeth == null || Singleton<Registry>.Instance == null) return;

            if (BlueSky == null)
                CreateBlueSky(pm);
            else
            {
                EnsureBlueSkyEffectAttached(pm);
                RegisterItemInRegistry(BlueSky);
                AddToProductLists(pm, BlueSky);
            }

            if (PristinePseudo == null) CreatePristinePseudo();
            else RegisterItemInRegistry(PristinePseudo);

            if (LiquidBlue == null)
            {
                if (BlueSky != null)
                    CreateLiquidBlue();
            }
            else
            {
                if (BlueSky != null && _customLiquidPrefab != null)
                {
                    var cookable = _customLiquidPrefab.GetComponentInChildren<CookableModule>(true);
                    if (cookable != null && cookable.Product == null)
                        cookable.Product = BlueSky;
                }
                RegisterItemInRegistry(LiquidBlue);
            }

            RefreshCustomIcons(pm);
            _definitionsReady = BlueSky != null && PristinePseudo != null && LiquidBlue != null;

            if (BlueSky != null && _pendingAvatarEquips.Count > 0)
                FlushPendingAvatarEquips(BlueSky);

            if (_definitionsReady)
            {
                try
                {
                    if (_labRecipe == null)
                        CreateAndRegisterRecipes(allowHeapScan: false);
                    TryInjectSingletonStationCanvas();
                }
                catch (Exception ex)
                {
                    LogWarn($"Early recipe registration failed (will retry after load): {ex.Message}");
                }
            }

            if (IconManagerReady())
                InjectPackagedIcons(Singleton<ProductIconManager>.Instance);
            else if (logMissingIcons)
                LogWarnOnce("icons-early", "ProductIconManager not available at pre-load; packaged icons will be injected after load (slots may show white until moved).");
        }

        private static Transform GetPrefabHolder()
        {
            if (_prefabHolder == null)
            {
                _prefabHolder = new GameObject("BlueSkyMod_PrefabHolder");
                _prefabHolder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_prefabHolder);
            }
            return _prefabHolder.transform;
        }

        // Pure Ephedrine precursor definition (name, price, stack limit, quality, unlock rank).
        // NOTE: If you change IDs, update `BlueSkyIds` in BlueSkySaveCleaner.cs so uninstall stays in sync.
        private static void CreatePristinePseudo()
        {
            var rawPseudo = Registry.GetItem(BlueSkyIds.VanillaPseudo);
            if (rawPseudo == null) return;

            if (!TryCast(rawPseudo, out QualityItemDefinition basePseudo))
            {
                LogError("Failed to cast 'pseudo' to QualityItemDefinition.");
                return;
            }

            PristinePseudo = UnityEngine.Object.Instantiate<QualityItemDefinition>(basePseudo);
            UnityEngine.Object.DontDestroyOnLoad(PristinePseudo);
            _pristinePseudoPtr               = PristinePseudo.Pointer;
            PristinePseudo.name              = BlueSkyLocalization.English.PristinePseudoName;
            PristinePseudo._legacyName       = _activeStrings.PristinePseudoName;
            PristinePseudo._legacyDescription = _activeStrings.PristinePseudoDescription;
            PristinePseudo._id               = BlueSkyIds.PristinePseudo;
            var cfg = ActiveConfig;
            PristinePseudo.BasePurchasePrice = cfg.PureEphedrinePrice;
            PristinePseudo.StackLimit        = cfg.PureEphedrineStackLimit;
            PristinePseudo.DefaultQuality    = EQuality.Heavenly;
            PristinePseudo._icon             = TintIcon(basePseudo.Icon, PureEphedrinePillColor, true);
            PristinePseudo.AvailableInDemo   = true;
            // Standard build inherits vanilla Pseudo's unlock rank; InstantUnlock clears rank gating.
            ApplyPureEphedrineRankGate(cfg.InstantUnlock);

            if (basePseudo.StationItem != null)
            {
                _customPseudoStationPrefab = UnityEngine.Object.Instantiate(basePseudo.StationItem.gameObject, GetPrefabHolder());
                _customPseudoStationPrefab.name = "StationItem_PureEphedrine";
                _customPseudoStationPrefab.SetActive(true);
                ApplyToAllRenderers(_customPseudoStationPrefab, ReplacePillMaterialsAction);

                var particles = _customPseudoStationPrefab.GetComponentsInChildren<ParticleSystem>(true);
                if (particles != null)
                {
                    for (int i = 0; i < particles.Length; i++)
                    {
                        if (particles[i] == null) continue;
                        var main = particles[i].main;
                        main.startColor = new ParticleSystem.MinMaxGradient((Color)PureEphedrinePillColor);
                    }
                }

                PristinePseudo.StationItem = _customPseudoStationPrefab.GetComponent<StationItem>();
            }

            RegisterItemInRegistry(PristinePseudo);
#if INSTANT_UNLOCK
            LogMsg("Registered Pure Ephedrine (Heavenly, Instant Unlock).");
#else
            LogMsg("Registered Pure Ephedrine (Heavenly).");
#endif
        }

        // The host's build variant decides the rank gate for everyone in co-op.
        private static void ApplyPureEphedrineRankGate(bool instantUnlock)
        {
            if (!TryCast(Registry.GetItem(BlueSkyIds.VanillaPseudo), out QualityItemDefinition basePseudo)) return;
            bool gated = !instantUnlock && basePseudo.RequiresLevelToPurchase;
            PristinePseudo.RequiredRank = instantUnlock ? default : basePseudo.RequiredRank;
            if (PristinePseudo.RequiresLevelToPurchase == gated) return;

            PristinePseudo.RequiresLevelToPurchase = gated;
            if (_mmpShopsReady) TryInjectPristinePseudoIntoShopInterfaces(); // refreshes lock state on open listings
        }

        // Liquid Meth (Blue) intermediate item & Lab Oven cook yield (`cookable.ProductQuantity`).
        private static void CreateLiquidBlue()
        {
            var originalDef = Registry.GetItem(BlueSkyIds.VanillaLiquidMeth);
            if (originalDef == null) return;

            if (TryCast(originalDef, out LiquidMethDefinition origLiquid))
            {
                var clonedLiquid = UnityEngine.Object.Instantiate<LiquidMethDefinition>(origLiquid);
                clonedLiquid.StaticLiquidColor   = BlueLiquidColor;
                clonedLiquid.LiquidVolumeColor   = BlueLiquidColor;
                clonedLiquid.PourParticlesColor  = BlueLiquidColor;
                clonedLiquid.CookableLiquidColor = BlueLiquidColor;
                clonedLiquid.CookableSolidColor  = CyanCrystalColor;
                LiquidBlue = clonedLiquid;
            }
            else
            {
                LiquidBlue = UnityEngine.Object.Instantiate<ItemDefinition>(originalDef);
            }

            UnityEngine.Object.DontDestroyOnLoad(LiquidBlue);
            _liquidBluePtr             = LiquidBlue.Pointer;
            LiquidBlue.name            = BlueSkyLocalization.English.LiquidBlueName;
            LiquidBlue._legacyName     = _activeStrings.LiquidBlueName;
            LiquidBlue._id             = BlueSkyIds.LiquidBlue;
            LiquidBlue.AvailableInDemo = true;

            ItemDefinition babyBlue = Registry.GetItem(BlueSkyIds.VanillaBabyBlue);
            LiquidBlue._icon = (babyBlue != null && babyBlue.Icon != null)
                ? babyBlue.Icon
                : TintIcon(originalDef.Icon, BlueLiquidColor);

            if (TryCast(originalDef, out StorableItemDefinition origStorable) &&
                TryCast(LiquidBlue,  out StorableItemDefinition blueStorable)  &&
                origStorable.StationItem != null)
            {
                _customLiquidPrefab = UnityEngine.Object.Instantiate(origStorable.StationItem.gameObject, GetPrefabHolder());
                _customLiquidPrefab.name = "StationItem_LiquidBlue";
                _customLiquidPrefab.SetActive(true);

                var cookable = _customLiquidPrefab.GetComponentInChildren<CookableModule>(true);
                if (cookable != null)
                {
                    cookable.Product         = BlueSky;
                    cookable.ProductQuantity = ActiveConfig.LabOvenYield;
                    cookable.LiquidColor     = BlueLiquidColor;
                    cookable.SolidColor      = CyanCrystalColor;
                }

                var pourable = _customLiquidPrefab.GetComponentInChildren<PourableModule>(true);
                if (pourable != null)
                {
                    pourable.LiquidColor        = BlueLiquidColor;
                    pourable.PourParticlesColor = BlueLiquidColor;
                }

                blueStorable.StationItem = _customLiquidPrefab.GetComponent<StationItem>();
            }

            RegisterItemInRegistry(LiquidBlue);
            LogMsg("Registered Liquid Meth (Blue).");
        }

        // Blue Sky Meth final product definition (display name, crystal colors, material glow).
        private static void CreateBlueSky(ProductManager pm)
        {
            BlueSky = UnityEngine.Object.Instantiate<MethDefinition>(pm.DefaultMeth);
            UnityEngine.Object.DontDestroyOnLoad(BlueSky);
            _blueSkyPtr               = BlueSky.Pointer;
            BlueSky.name              = BlueSkyLocalization.English.BlueSkyName;
            BlueSky._legacyName       = _activeStrings.BlueSkyName;
            BlueSky._isCustomProduct  = true;
            BlueSky._productName      = _activeStrings.BlueSkyName;
            BlueSky._id               = BlueSkyIds.BlueSky;
            var cfg = ActiveConfig;
            float effectivePrice      = cfg.EffectiveBlueSkyPrice;
            BlueSky.BasePrice         = effectivePrice;
            BlueSky.MarketValue       = effectivePrice;
            BlueSky.BaseAddictiveness = cfg.BlueSkyAddictiveness;
            BlueSky._icon             = TintIcon(pm.DefaultMeth.Icon, CyanCrystalColor);
            BlueSky.AvailableInDemo   = true;

            var newSettings = new MethAppearanceSettings(CyanCrystalColor, BlueSkySecondaryColor);
            BlueSky.TintColor = newSettings.MainColor;
            try
            {
                BlueSky.AppearanceSettings = newSettings;
            }
            catch (Exception ex)
            {
                LogWarnOnce("appearance-settings", $"Setting Blue Sky appearance failed: {ex.Message}");
            }

            if (BlueSky.CrystalMaterial != null)
            {
                Color emission = Color.Lerp(Color.black, newSettings.MainColor, 0.08f);
                BlueSky.CrystalMaterial = CreateTintedMaterial(BlueSky.CrystalMaterial, "BlueSky_Mat", newSettings.MainColor, emission);
            }

            BlueSky.Properties = new List<Effect>();
            EnsureBlueSkyEffectAttached(pm);

            RegisterItemInRegistry(BlueSky);
            AddToProductLists(pm, BlueSky);

            LogMsg("Registered Blue Sky Meth.");
        }

        // Custom '99.1% Pure' drug effect metadata (name, description, tier, pricing bonus).
        // Uses `Refreshing` as a no-op vanilla Effect base class so custom runtime behavior lives in our patches.
        private static Effect GetOrCreateBlueSkyEffect()
        {
            if (_blueSkyEffect != null) return _blueSkyEffect;

            try
            {
                var effect = ScriptableObject.CreateInstance<Refreshing>();
                UnityEngine.Object.DontDestroyOnLoad(effect);
                effect.name                         = BlueSkyIds.BlueSkyEffect;
                effect.ID                           = BlueSkyIds.BlueSkyEffect;
                effect._name                        = _activeStrings.BlueSkyEffectName;
                effect._localizedName               = new LocalizedString();
                effect.Description                  = _activeStrings.BlueSkyEffectDescription;
                var cfg = ActiveConfig;
                effect.Tier                         = 5;
                effect.Addictiveness                = cfg.BlueSkyAddictiveness;
                effect.ProductColor                 = CyanCrystalColor;
                effect.LabelColor                   = CyanCrystalColor;
                effect.ValueChange                  = 0;
                effect.ValueMultiplier              = 1.0f;
                effect.AddBaseValueMultiple         = cfg.PurityValueBonus;
                effect.MixDirection                 = Vector2.zero;
                effect.MixMagnitude                 = 0f;
                effect.ImplementedPriorMixingRework = true;

                _blueSkyEffect    = effect;
                _blueSkyEffectPtr = effect.Pointer;
                LogMsg("Registered custom effect '99.1% Pure' (bluesky_purity).");
            }
            catch (Exception ex)
            {
                LogWarnOnce("bluesky-effect-create", $"Creating custom effect '99.1% Pure' failed: {ex.Message}");
            }

            return _blueSkyEffect;
        }

        private static void EnsureBlueSkyEffectInProductManager(Effect effect, ProductManager pm = null)
        {
            if (effect == null) return;
            try
            {
                if (pm == null) pm = NetworkSingleton<ProductManager>.Instance;
                if (pm == null) return;

                int pmId = pm.GetInstanceID();
                var current = pm._allEffects;
                int count = current != null ? current.Length : 0;

                for (int i = 0; i < count; i++)
                {
                    var e = current[i];
                    if (e != null && string.Equals(e.ID, effect.ID, StringComparison.OrdinalIgnoreCase))
                    {
                        _effectRegisteredProductManagerId = pmId;
                        return;
                    }
                }

                var updated = new Il2CppReferenceArray<Effect>(count + 1);
                for (int i = 0; i < count; i++)
                    updated[i] = current[i];
                updated[count] = effect;
                pm._allEffects = updated;
                _effectRegisteredProductManagerId = pmId;
            }
            catch (Exception ex)
            {
                LogWarnOnce("pm-effect-catalog", $"Registering '99.1% Pure' in ProductManager._allEffects failed: {ex.Message}");
            }
        }

        private static void EnsureBlueSkyEffectInMethMixMap(Effect effect, ProductManager pm = null)
        {
            if (effect == null) return;
            try
            {
                if (pm == null) pm = NetworkSingleton<ProductManager>.Instance;
                var map = pm?.GetMixerMap(EDrugType.Methamphetamine);
                var effects = map?.Effects;
                if (effects == null) return;

                for (int i = 0; i < effects.Count; i++)
                {
                    var entry = effects[i];
                    if (entry?.Property != null &&
                        string.Equals(entry.Property.ID, effect.ID, StringComparison.OrdinalIgnoreCase))
                        return;
                }

                effects.Add(new MixerMapEffect
                {
                    Property = effect,
                    Position = new Vector2(999f, 999f),
                    Radius   = 0.001f
                });
            }
            catch (Exception ex)
            {
                LogWarnOnce("bluesky-mixmap", $"Registering '99.1% Pure' in MethMixMap failed: {ex.Message}");
            }
        }

        private static void EnsureBlueSkyEffectAttached(ProductManager pm = null)
        {
            if (BlueSky == null) return;
            var effect = GetOrCreateBlueSkyEffect();
            if (effect == null) return;

            EnsureBlueSkyEffectInProductManager(effect, pm);
            EnsureBlueSkyEffectInMethMixMap(effect, pm);

            var props = BlueSky.Properties;
            if (props == null)
            {
                props = new List<Effect>();
                BlueSky.Properties = props;
            }

            for (int i = props.Count - 1; i >= 0; i--)
            {
                var existing = props[i];
                if (existing == null) continue;
                if (existing == effect) return;
                if (string.Equals(existing.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                    props.RemoveAt(i);
            }
            props.Add(effect);
        }

        private static void RemoveCustomItemsFromRuntimeRegistries()
        {
            try
            {
                var registry = Singleton<Registry>.Instance;
                if (registry != null)
                {
                    if (BlueSky != null && Registry.GetItem(BlueSky.ID) != null)
                        registry.RemoveFromRegistry(BlueSky);
                    if (PristinePseudo != null && Registry.GetItem(PristinePseudo.ID) != null)
                        registry.RemoveFromRegistry(PristinePseudo);
                    if (LiquidBlue != null && Registry.GetItem(LiquidBlue.ID) != null)
                        registry.RemoveFromRegistry(LiquidBlue);
                }
            }
            catch { }

            try
            {
                if (BlueSky != null)
                {
                    ProductManager.DiscoveredProducts?.Remove(BlueSky);
                    ProductManager.ListedProducts?.Remove(BlueSky);
                    ProductManager.FavouritedProducts?.Remove(BlueSky);
                }

                var pm = NetworkSingleton<ProductManager>.Instance;
                if (pm != null)
                {
                    if (BlueSky != null)
                    {
                        pm.AllProducts?.Remove(BlueSky);
                        if (pm._productNames != null)
                        {
                            pm._productNames.Remove(BlueSky.Name);
                            for (int i = 0; i < BlueSkyLocalization.AllLanguages.Length; i++)
                                pm._productNames.Remove(BlueSkyLocalization.AllLanguages[i].BlueSkyName);
                        }
                        var prices = pm._productPrices;
                        if (prices != null && prices.ContainsKey(BlueSky))
                            prices.Remove(BlueSky);
                    }

                    var allEffects = pm._allEffects;
                    if (allEffects != null && allEffects.Length > 0)
                    {
                        var kept = new System.Collections.Generic.List<Effect>(allEffects.Length);
                        bool removedAny = false;
                        for (int i = 0; i < allEffects.Length; i++)
                        {
                            var e = allEffects[i];
                            if (e != null && string.Equals(e.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                            {
                                removedAny = true;
                                continue;
                            }
                            kept.Add(e);
                        }
                        if (removedAny)
                        {
                            var rebuilt = new Il2CppReferenceArray<Effect>(kept.Count);
                            for (int i = 0; i < kept.Count; i++)
                                rebuilt[i] = kept[i];
                            pm._allEffects = rebuilt;
                        }
                    }
                    _effectRegisteredProductManagerId = 0;

                    var mixEffects = pm.GetMixerMap(EDrugType.Methamphetamine)?.Effects;
                    if (mixEffects != null)
                    {
                        for (int i = mixEffects.Count - 1; i >= 0; i--)
                        {
                            var entry = mixEffects[i];
                            if (entry?.Property != null &&
                                string.Equals(entry.Property.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                                mixEffects.RemoveAt(i);
                        }
                    }
                }
            }
            catch { }

            RemovePristinePseudoFromPhoneAndShops();
        }

        private static void RemovePristinePseudoFromSupplierDatas(bool scanSceneSuppliers = true)
        {
            try
            {
                for (int i = _modifiedSupplierDatas.Count - 1; i >= 0; i--)
                {
                    StripPristinePseudoFromSupplierData(_modifiedSupplierDatas[i]);
                    _modifiedSupplierDatas.RemoveAt(i);
                }

                if (scanSceneSuppliers)
                {
                    var registry = NPCManager.NPCRegistry;
                    if (registry != null && registry.Count > 0)
                    {
                        for (int i = 0; i < registry.Count; i++)
                        {
                            if (TryCast(registry[i], out Supplier s))
                                StripPristinePseudoFromSupplierData(s.SupplierData);
                        }
                    }
                    else
                    {
                        var suppliers = FindAllLoadedObjects<Supplier>();
                        for (int i = 0; i < suppliers.Length; i++)
                            StripPristinePseudoFromSupplierData(suppliers[i]?.SupplierData);
                    }
                }
            }
            catch { }
        }

        private static void StripPristinePseudoFromSupplierData(SupplierNPCData data)
        {
            var listings = data?.DeliveryShopListings;
            if (listings == null || listings.Length == 0) return;

            bool removed = false;
            var kept = new System.Collections.Generic.List<PhoneShopInterface.Listing>(listings.Length);
            for (int j = 0; j < listings.Length; j++)
            {
                var l = listings[j];
                if (l?.Item != null && string.Equals(l.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase))
                {
                    removed = true;
                    continue;
                }
                kept.Add(l);
            }
            if (removed)
            {
                var rebuilt = new Il2CppReferenceArray<PhoneShopInterface.Listing>(kept.Count);
                for (int j = 0; j < kept.Count; j++)
                    rebuilt[j] = kept[j];
                data.DeliveryShopListings = rebuilt;
            }
        }

        private static void RemovePristinePseudoFromPhoneAndShops()
        {
            RemovePristinePseudoFromSupplierDatas();

            try
            {
                var deliveryApp = PlayerSingleton<DeliveryApp>.Instance;
                var deliveryShops = deliveryApp?.deliveryShops;
                if (deliveryShops != null)
                {
                    for (int i = 0; i < deliveryShops.Count; i++)
                    {
                        var shop = deliveryShops[i];
                        var entries = shop?.listingEntries;
                        if (entries == null) continue;
                        bool removedAny = false;
                        for (int j = entries.Count - 1; j >= 0; j--)
                        {
                            var entry = entries[j];
                            if (entry?.MatchingListing?.Item != null &&
                                string.Equals(entry.MatchingListing.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase))
                            {
                                entries.RemoveAt(j);
                                UnityEngine.Object.Destroy(entry.gameObject);
                                removedAny = true;
                            }
                        }
                        if (removedAny)
                            shop.RefreshShop();
                    }
                }
            }
            catch { }

            try
            {
                var allShops = ShopInterface.AllShops;
                if (allShops != null)
                {
                    for (int i = 0; i < allShops.Count; i++)
                    {
                        var s1Shop = allShops[i];
                        var listings = s1Shop?.Listings;
                        if (listings != null)
                        {
                            for (int j = listings.Count - 1; j >= 0; j--)
                            {
                                var l = listings[j];
                                if (l?.Item != null && string.Equals(l.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase))
                                    listings.RemoveAt(j);
                            }
                        }

                        var uiEntries = s1Shop?.listingUI;
                        if (uiEntries != null)
                        {
                            for (int j = uiEntries.Count - 1; j >= 0; j--)
                            {
                                var ui = uiEntries[j];
                                if (ui?.Listing?.Item != null &&
                                    string.Equals(ui.Listing.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase))
                                {
                                    uiEntries.RemoveAt(j);
                                    UnityEngine.Object.Destroy(ui.gameObject);
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static bool ProductHasBlueSkyEffect(ProductItemInstance product)
        {
            return DefinitionHasBlueSkyEffect(product?.Definition);
        }

        private static bool DefinitionHasBlueSkyEffect(ItemDefinition def)
        {
            if (ReferenceEquals(def, null)) return false;
            IntPtr ptr = def.Pointer;
            if (ptr == IntPtr.Zero) return false;
            if (ptr == _blueSkyPtr) return true;
            if (!TryCast(def, out ProductDefinition productDef)) return false;

            var props = productDef.Properties;
            if (props == null) return false;
            for (int i = 0; i < props.Count; i++)
            {
                var p = props[i];
                if (ReferenceEquals(p, null)) continue;
                if ((_blueSkyEffectPtr != IntPtr.Zero && p.Pointer == _blueSkyEffectPtr) ||
                    string.Equals(p.ID, BlueSkyIds.BlueSkyEffect, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string GetItemInstanceId(ItemInstance item)
        {
            if (item == null) return null;
            return !string.IsNullOrEmpty(item.ID) ? item.ID : item.Definition?.ID;
        }

        private static void DiscoverBlueSky(ProductManager pm)
        {
            if (pm == null || BlueSky == null) return;
            var discovered = ProductManager.DiscoveredProducts;
            if (discovered != null && discovered.Contains(BlueSky)) return;

            if (pm.IsServerInitialized || !pm.IsClientInitialized)
                pm.SetProductDiscovered(null, BlueSky.ID, false);
            else
                pm.DiscoverProduct(BlueSky.ID);
        }

        // Backfills Products App discovery on existing v1.9.1 saves that already hold Blue Sky or a derived mix.
        private static void TryDiscoverExistingBlueSky(ProductManager pm)
        {
            if (_suppressInjectionThisLoad || pm == null || BlueSky == null) return;
            if (!pm.IsServerInitialized && pm.IsClientInitialized) return;

            try
            {
                var discovered = ProductManager.DiscoveredProducts;
                if (discovered != null && discovered.Contains(BlueSky)) return;

                bool found = false;
                if (discovered != null)
                {
                    for (int i = 0; i < discovered.Count; i++)
                    {
                        if (DefinitionHasBlueSkyEffect(discovered[i]))
                        {
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    var hotbar = PlayerSingleton<PlayerInventory>.Instance?.hotbarSlots;
                    if (hotbar != null)
                    {
                        for (int i = 0; i < hotbar.Count; i++)
                        {
                            if (string.Equals(GetItemInstanceId(hotbar[i]?.ItemInstance), BlueSkyIds.BlueSky, StringComparison.OrdinalIgnoreCase))
                            {
                                found = true;
                                break;
                            }
                        }
                    }
                }

                bool canOwnBlueSkyInWorld = true;
                if (!found && PristinePseudo != null && PristinePseudo.RequiresLevelToPurchase)
                {
                    var levelManager = NetworkSingleton<LevelManager>.Instance;
                    if (levelManager != null && levelManager.GetFullRank() < PristinePseudo.RequiredRank)
                        canOwnBlueSkyInWorld = false;
                }

                if (!found && canOwnBlueSkyInWorld)
                {
                    var ownedProps = Property.OwnedProperties;
                    if (ownedProps != null && ownedProps.Count > 0)
                    {
                        for (int i = 0; i < ownedProps.Count && !found; i++)
                        {
                            var container = ownedProps[i]?.Container;
                            if (container == null) continue;
                            var storages = container.GetComponentsInChildren<StorageEntity>(true);
                            if (storages == null) continue;
                            for (int j = 0; j < storages.Length; j++)
                            {
                                var s = storages[j];
                                if (s != null && SlotsContainItem(s.ItemSlots, BlueSkyIds.BlueSky))
                                {
                                    found = true;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        var storages = FindAllLoadedObjects<StorageEntity>();
                        for (int i = 0; i < storages.Length; i++)
                        {
                            var s = storages[i];
                            if (s != null && s.gameObject.scene.IsValid() && SlotsContainItem(s.ItemSlots, BlueSkyIds.BlueSky))
                            {
                                found = true;
                                break;
                            }
                        }
                    }
                }

                if (!found && canOwnBlueSkyInWorld)
                {
                    var npcRegistry = NPCManager.NPCRegistry;
                    if (npcRegistry != null && npcRegistry.Count > 0)
                    {
                        for (int i = 0; i < npcRegistry.Count; i++)
                        {
                            if (TryCast(npcRegistry[i], out Dealer d) && SlotsContainItem(d.ItemSlots, BlueSkyIds.BlueSky))
                            {
                                found = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        var dealers = FindAllLoadedObjects<Dealer>();
                        for (int i = 0; i < dealers.Length; i++)
                        {
                            var d = dealers[i];
                            if (d != null && d.gameObject.scene.IsValid() && SlotsContainItem(d.ItemSlots, BlueSkyIds.BlueSky))
                            {
                                found = true;
                                break;
                            }
                        }
                    }
                }

                if (found)
                {
                    AddToProductLists(pm, BlueSky);
                    DiscoverBlueSky(pm);
                    LogMsg("Discovered Blue Sky Meth from existing save data.");
                }
            }
            catch (Exception ex)
            {
                LogWarnOnce("discover-existing", $"Checking existing save for Blue Sky discovery failed: {ex.Message}");
            }
        }

        private static bool SlotsContainItem(List<ItemSlot> slots, string itemId)
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++)
            {
                if (string.Equals(GetItemInstanceId(slots[i]?.ItemInstance), itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static class Player_ApplyEffects_Patch
        {
            public static void Postfix(ProductItemInstance __instance, Player __0)
            {
                if (_suppressInjectionThisLoad || __0 == null) return;
                try
                {
                    if (!ProductHasBlueSkyEffect(__instance)) return;
                    ApplyBlueSkyToNativePlayer(__0);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("bluesky-player-apply", $"Applying '99.1% Pure' effect to player failed: {ex.Message}");
                }
            }
        }

        public static class Player_ClearEffects_Patch
        {
            public static void Postfix(ProductItemInstance __instance, Player __0)
            {
                if (_suppressInjectionThisLoad || __0 == null) return;
                try
                {
                    if (!ProductHasBlueSkyEffect(__instance)) return;
                    ClearBlueSkyFromNativePlayer(__0);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("bluesky-player-clear", $"Clearing '99.1% Pure' effect from player failed: {ex.Message}");
                }
            }
        }

        public static class Npc_ApplyEffects_Patch
        {
            public static void Prefix(ProductItemInstance __instance, S1Npc __0)
            {
                if (_suppressInjectionThisLoad || __0 == null || _blueSkyAffectedNpcIds.Count == 0) return;
                try
                {
                    int npcId = __0.GetInstanceID();
                    if (_blueSkyAffectedNpcIds.Contains(npcId))
                        ClearBlueSkyFromNativeNpc(__0);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("bluesky-npc-switch-clear", $"Clearing previous '99.1% Pure' effect on product switch failed: {ex.Message}");
                }
            }

            public static void Postfix(ProductItemInstance __instance, S1Npc __0)
            {
                if (_suppressInjectionThisLoad || __0 == null) return;
                try
                {
                    if (!ProductHasBlueSkyEffect(__instance)) return;
                    ApplyBlueSkyToNativeNpc(__0);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("bluesky-npc-apply", $"Applying '99.1% Pure' effect to NPC failed: {ex.Message}");
                }
            }
        }

        public static class Npc_ClearEffects_Patch
        {
            public static void Postfix(ProductItemInstance __instance, S1Npc __0)
            {
                if (_suppressInjectionThisLoad || __0 == null) return;
                try
                {
                    int npcId = __0.GetInstanceID();
                    if (!ProductHasBlueSkyEffect(__instance) && !_blueSkyAffectedNpcIds.Contains(npcId))
                        return;
                    ClearBlueSkyFromNativeNpc(__0);
                }
                catch (Exception ex)
                {
                    LogWarnOnce("bluesky-npc-clear", $"Clearing '99.1% Pure' effect from NPC failed: {ex.Message}");
                }
            }
        }

        private static void ApplyAvatarBlueSkyVisuals(S1Avatar avatar)
        {
            if (avatar == null) return;

            if (avatar.Effects != null)
                avatar.Effects.OverrideEyeColor(CyanCrystalColor, 1.2f, true);

            if (avatar.EmotionManager != null)
                avatar.EmotionManager.AddEmotionOverride("Meth", BlueSkyIds.BlueSkyEffect, 0f, 1);
        }

        private static void ClearAvatarBlueSkyVisuals(S1Avatar avatar)
        {
            if (avatar == null) return;

            if (avatar.Effects != null)
                avatar.Effects.ResetEyeColor(true);

            if (avatar.EmotionManager != null)
                avatar.EmotionManager.RemoveEmotionOverride(BlueSkyIds.BlueSkyEffect);
        }

        // Player consumption effects (move speed multiplier, stamina refill, FoV, shake, post-processing).
        // IMPORTANT (MP): Always guard camera/movement/post-processing behind `if (target != Player.Local) return;`
        // so remote players consuming Blue Sky only update their avatar visuals on other clients.
        private static void ApplyBlueSkyToNativePlayer(Player target)
        {
            if (target == null) return;

            ApplyAvatarBlueSkyVisuals(target.Avatar);

            if (target != Player.Local) return;

            _localPlayerHighOnBlueSky = true;

            var movement = PlayerSingleton<PlayerMovement>.Instance;
            if (movement != null)
                movement.SetStamina(PlayerMovement.StaminaReserveMax, true);

            ApplyLocalPlayerBlueSkyOverrides(triggerShake: true);
        }

        private static void ApplyLocalPlayerBlueSkyOverrides(bool triggerShake)
        {
            var cfg = ActiveConfig;

            var movement = PlayerSingleton<PlayerMovement>.Instance;
            if (movement != null)
            {
                movement.MoveSpeedMultiplierStack?.Remove(BlueSkyIds.BlueSkyEffect);
                if (cfg.PlayerSpeedMultiplier > 1.001f)
                    movement.MoveSpeedMultiplierStack?.Add(new FloatStack.StackEntry(BlueSkyIds.BlueSkyEffect, cfg.PlayerSpeedMultiplier, FloatStack.EStackMode.Multiplicative, 0));
            }

            var cam = PlayerSingleton<PlayerCamera>.Instance;
            if (cam != null)
            {
                cam.FoVChangeSmoother?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                if (cfg.PlayerFovBoost > 0.01f)
                    cam.FoVChangeSmoother?.AddOverride(cfg.PlayerFovBoost, 1, BlueSkyIds.BlueSkyEffect);
                if (triggerShake && cfg.PlayerCameraShake > 0.001f)
                    cam.StartCameraShake(cfg.PlayerCameraShake, 0.75f, true);
            }

            var pp = Singleton<PostProcessingManager>.Instance;
            if (pp != null)
            {
                float vis = cfg.PlayerVisualIntensity;
                pp.SaturationController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                pp.ChromaticAberrationController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                pp.BloomController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);

                if (vis > 0.001f)
                {
                    pp.SaturationController?.AddOverride(30f * vis, 1, BlueSkyIds.BlueSkyEffect);
                    pp.ChromaticAberrationController?.AddOverride(0.22f * vis, 1, BlueSkyIds.BlueSkyEffect);
                    pp.BloomController?.AddOverride(1f + 0.35f * vis, 1, BlueSkyIds.BlueSkyEffect);
                }
            }
        }

        private static void ClearBlueSkyFromNativePlayer(Player target)
        {
            if (target == null) return;

            ClearAvatarBlueSkyVisuals(target.Avatar);

            if (target == Player.Local)
                ClearLocalPlayerBlueSkyEffects();
        }

        private static void ClearLocalPlayerBlueSkyEffects()
        {
            _localPlayerHighOnBlueSky = false;
            try
            {
                var movement = PlayerSingleton<PlayerMovement>.Instance;
                movement?.MoveSpeedMultiplierStack?.Remove(BlueSkyIds.BlueSkyEffect);

                var cam = PlayerSingleton<PlayerCamera>.Instance;
                cam?.FoVChangeSmoother?.RemoveOverride(BlueSkyIds.BlueSkyEffect);

                var pp = Singleton<PostProcessingManager>.Instance;
                if (pp != null)
                {
                    pp.SaturationController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                    pp.ChromaticAberrationController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                    pp.BloomController?.RemoveOverride(BlueSkyIds.BlueSkyEffect);
                }
            }
            catch { }
        }

        // NPC consumption effects (glowing blue eyes, emotion, voice line, walk speed boost).
        // IMPORTANT (MP): Only adjust NPCSpeedController on host/SP (`IsServerInitialized || !IsClientInitialized`);
        // clients receive NPC movement from the server. On clear, reset to 1f matching vanilla drug effects.
        private static void ApplyBlueSkyToNativeNpc(S1Npc npc)
        {
            if (npc == null) return;
            int npcId = npc.GetInstanceID();
            _blueSkyAffectedNpcIds.Add(npcId);
            ApplyAvatarBlueSkyVisuals(npc.Avatar);

            if (npc.IsServerInitialized || !npc.IsClientInitialized)
            {
                var sc = npc.Movement?.SpeedController;
                if (sc != null)
                {
                    float baseMult = Mathf.Max(0.1f, sc._speedMultiplier);
                    float applied = Mathf.Min(baseMult * ActiveConfig.NpcSpeedMultiplier, BlueSkyConfigValues.NpcMaxSpeedCap);
                    sc.SetSpeedMultiplier(applied);
                }
            }

            if (npc.Avatar == null || !npc.Avatar.IsCulled)
                npc.PlayVO(EVOLineType.Surprised, false);
        }

        private static void ClearBlueSkyFromNativeNpc(S1Npc npc)
        {
            if (npc == null) return;
            int npcId = npc.GetInstanceID();
            _blueSkyAffectedNpcIds.Remove(npcId);
            ClearAvatarBlueSkyVisuals(npc.Avatar);

            if (npc.IsServerInitialized || !npc.IsClientInitialized)
            {
                var sc = npc.Movement?.SpeedController;
                if (sc != null)
                    sc.SetSpeedMultiplier(1f);
            }
        }

        private static void AddToProductLists(ProductManager pm, MethDefinition product)
        {
            if (pm == null || product == null) return;

            if (pm.AllProducts != null && !pm.AllProducts.Contains(product))
                pm.AllProducts.Add(product);
            if (pm._productNames != null && !pm._productNames.Contains(product.Name))
                pm._productNames.Add(product.Name);

            var prices = pm._productPrices;
            if (prices != null && !prices.ContainsKey(product))
                prices.Add(product, Mathf.Min(product.MarketValue, BlueSkyConfigValues.MaxAskingPrice));
        }

        private static void RegisterItemInRegistry(ItemDefinition item)
        {
            var registry = Singleton<Registry>.Instance;
            if (registry == null || item == null) return;

            if (Registry.GetItem(item.ID) != null)
                return;

            registry.AddToRegistry(item);

            if (Registry.GetItem(item.ID) == null)
                LogWarn($"Registry.AddToRegistry did not register '{item.ID}'.");
        }

        // Chemistry Station recipe for Blue Meth (title, cook duration, ingredients, output quantity).
        // NOTE: If you change the output item or quantity, update `BlueSkyIds.LabRecipeId` in BlueSkySaveCleaner.cs.
        private static void CreateAndRegisterRecipes(bool allowHeapScan = true)
        {
            if (_labRecipe != null) return;

            var acid       = Registry.GetItem(BlueSkyIds.VanillaAcid);
            var phosphorus = Registry.GetItem(BlueSkyIds.VanillaPhosphorus);
            StationRecipe vanillaLiquidMethRecipe = FindVanillaStationRecipe(BlueSkyIds.VanillaLiquidMeth, allowHeapScan);
            if (vanillaLiquidMethRecipe == null && !allowHeapScan)
                return;

            if (PristinePseudo == null || LiquidBlue == null || BlueSky == null)
                LogWarn("One or more custom definitions failed to create — dependent recipes will be skipped.");

            if (acid != null && phosphorus != null && PristinePseudo != null && LiquidBlue != null)
            {
                _labRecipe = vanillaLiquidMethRecipe != null
                    ? UnityEngine.Object.Instantiate<StationRecipe>(vanillaLiquidMethRecipe)
                    : ScriptableObject.CreateInstance<StationRecipe>();

                UnityEngine.Object.DontDestroyOnLoad(_labRecipe);
                _labRecipe.name             = BlueSkyIds.LabRecipe;
                var recipeTitle = new LocalizableString();
                recipeTitle.SetNonLocalizedString(_activeStrings.LabRecipeTitle);
                recipeTitle.SetMode(LocalizableString.EMode.NonLocalized);
                _labRecipe._recipeTitle     = recipeTitle;
                _labRecipe.CookTime_Mins    = ActiveConfig.CookTimeMinutes;
                _labRecipe.Unlocked         = true;
                _labRecipe.FinalLiquidColor = BlueLiquidColor;

                var labIngredients = new List<StationRecipe.IngredientQuantity>();
                labIngredients.Add(CreateIngredient(PristinePseudo, 1));
                labIngredients.Add(CreateIngredient(acid,           1));
                labIngredients.Add(CreateIngredient(phosphorus,     1));
                _labRecipe.Ingredients = labIngredients;
                _labRecipe.Product = new StationRecipe.ItemQuantity { Item = LiquidBlue, Quantity = 1 };
            }
        }

        private static StationRecipe.IngredientQuantity CreateIngredient(ItemDefinition item, int quantity)
        {
            var items = new List<ItemDefinition>();
            items.Add(item);
            return new StationRecipe.IngredientQuantity { Items = items, Quantity = quantity };
        }

        private static StationRecipe FindVanillaStationRecipe(string productItemId, bool allowHeapScan = true)
        {
            try
            {
                var canvasRecipes = Singleton<ChemistryStationInterface>.Instance?.Recipes;
                if (canvasRecipes != null)
                {
                    for (int i = 0; i < canvasRecipes.Count; i++)
                    {
                        var r = canvasRecipes[i];
                        if (r != null && r.Product?.Item?.ID == productItemId)
                            return r;
                    }
                }
            }
            catch { }

            if (!allowHeapScan) return null;

            var allRecipes = FindAllLoadedObjects<StationRecipe>();
            for (int i = 0; i < allRecipes.Length; i++)
            {
                var r = allRecipes[i];
                if (r != null && r.Product?.Item?.ID == productItemId)
                    return r;
            }
            return null;
        }

        private static void StartShopInjection()
        {
            if (_shopToken == null && PristinePseudo != null)
                _shopToken = MelonCoroutines.Start(InjectShopListingsRoutine());
        }

        private static IEnumerator InjectShopListingsRoutine()
        {
            try
            {
                bool shopsDone     = false;
                bool deliveryDone  = false;
                bool suppliersDone = false;
                bool triedSupplierHeapFallback = false;
                float waited       = 0f;

                while (waited < 30f)
                {
                    if (!shopsDone)
                        shopsDone = TryInjectPristinePseudoIntoShopInterfaces();
                    if (shopsDone && !deliveryDone)
                        deliveryDone = TryInjectPristinePseudoIntoDeliveryShops();
                    if (!suppliersDone)
                    {
                        bool doFallback = waited >= 10f && !triedSupplierHeapFallback;
                        if (doFallback) triedSupplierHeapFallback = true;
                        suppliersDone = TryInjectPristinePseudoIntoSuppliers(allowHeapFallback: doFallback);
                    }

                    if (shopsDone && deliveryDone && suppliersDone) break;
                    waited += 0.25f;
                    yield return _shopPollWait;
                }

                _mmpShopsReady = shopsDone && deliveryDone && suppliersDone;
                UpdateModManagerPlusStatus();

                if (!shopsDone || !deliveryDone || !suppliersDone)
                {
                    var missing = new System.Collections.Generic.List<string>(3);
                    if (!shopsDone) missing.Add("shop interface");
                    if (!deliveryDone) missing.Add("Delivery App");
                    if (!suppliersDone) missing.Add("supplier dead-drop menu");
                    LogWarn($"Pure Ephedrine injection timed out for: {string.Join(", ", missing)}.");
                }
            }
            finally
            {
                _shopToken = null;
            }
        }

        // Shop / Supplier injection rules (in-person shop, Delivery App, and Messages dead drops).
        // Adds Pure Ephedrine to every ShopInterface, DeliveryShop, and Supplier selling vanilla Pseudo (e.g. Shirley Watts).
        private static bool TryInjectPristinePseudoIntoShops(bool includeDeliveryShops = true, bool includeSuppliers = true)
        {
            if (PristinePseudo == null) return false;

            bool shopsReady     = TryInjectPristinePseudoIntoShopInterfaces();
            bool deliveryReady  = !includeDeliveryShops || (shopsReady && TryInjectPristinePseudoIntoDeliveryShops());
            bool suppliersReady = !includeSuppliers || TryInjectPristinePseudoIntoSuppliers();

            return shopsReady && deliveryReady && suppliersReady;
        }

        private static bool TryInjectPristinePseudoIntoShopInterfaces()
        {
            if (PristinePseudo == null || AwaitingHostConfig) return false;

            bool injectedAny = false;
            try
            {
                var allShops = ShopInterface.AllShops;
                if (allShops == null) return false;

                for (int i = 0; i < allShops.Count; i++)
                {
                    var s1Shop = allShops[i];
                    if (s1Shop == null) continue;

                    var vanillaPseudoListing = s1Shop.GetListing(BlueSkyIds.VanillaPseudo);
                    bool sellsVanillaPseudo = vanillaPseudoListing != null;
                    var listing = s1Shop.GetListing(BlueSkyIds.PristinePseudo);

                    if (listing == null && sellsVanillaPseudo && s1Shop.Listings != null)
                    {
                        listing = new ShopListing
                        {
                            Item           = PristinePseudo,
                            name           = PristinePseudo.Name,
                            LimitedStock   = false,
                            DefaultStock   = -1,
                            CanBeDelivered = true
                        };
                        s1Shop.Listings.Add(listing);
                        listing.Initialize(s1Shop);
                        s1Shop.CreateListingUI(listing);
                        LogMsg($"Added Pure Ephedrine to shop '{s1Shop.ShopName}'.");
                    }

                    if (listing == null) continue;

                    if (PristinePseudo.RequiresLevelToPurchase)
                    {
                        var levelManager = NetworkSingleton<LevelManager>.Instance;
                        if (levelManager != null)
                        {
                            int lmId = levelManager.GetInstanceID();
                            if (lmId != _unlockableAddedForLevelManagerId)
                            {
                                levelManager.AddUnlockable(new Unlockable(PristinePseudo.RequiredRank, PristinePseudo.Name, PristinePseudo.Icon));
                                _unlockableAddedForLevelManagerId = lmId;
                            }
                        }
                    }

                    listing.CanBeDelivered = true;
                    s1Shop.RefreshUnlockStatus();
                    if (s1Shop.IsOpen)
                        s1Shop.RefreshShownItems();
                    injectedAny = true;
                }
            }
            catch (Exception ex)
            {
                LogWarnOnce("shop-listing-sync", $"Refreshing shop listing state failed: {ex.Message}");
            }

            return injectedAny;
        }

        // Ensures already-initialized Delivery App shops (e.g. Shirley Watts) display Pure Ephedrine.
        private static bool TryInjectPristinePseudoIntoDeliveryShops()
        {
            if (PristinePseudo == null) return false;
            try
            {
                var deliveryApp = PlayerSingleton<DeliveryApp>.Instance;
                var deliveryShops = deliveryApp?.deliveryShops;
                if (deliveryShops == null || deliveryShops.Count == 0) return false;

                bool syncedAny = false;
                for (int i = 0; i < deliveryShops.Count; i++)
                {
                    var shop = deliveryShops[i];
                    if (shop == null || shop.MatchingShop == null) continue;

                    var listing = shop.MatchingShop.GetListing(BlueSkyIds.PristinePseudo);
                    if (listing == null || !listing.CanBeDelivered) continue;

                    if (EnsureDeliveryShopListingEntry(shop, listing))
                        syncedAny = true;
                }
                return syncedAny;
            }
            catch (Exception ex)
            {
                LogWarnOnce("delivery-shop-sync", $"Syncing Pure Ephedrine into Delivery App failed: {ex.Message}");
                return false;
            }
        }

        private static bool EnsureDeliveryShopListingEntry(DeliveryShop shop, ShopListing listing)
        {
            if (shop == null || listing == null) return false;
            var entries = shop.listingEntries;
            if (entries == null || shop.ListingEntryPrefab == null || shop.ListingContainer == null) return false;

            for (int i = 0; i < entries.Count; i++)
            {
                var existing = entries[i];
                if (existing?.MatchingListing == listing ||
                    (existing?.MatchingListing?.Item != null &&
                     string.Equals(existing.MatchingListing.Item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase)))
                {
                    shop.RefreshShop();
                    return true;
                }
            }

            var newEntry = UnityEngine.Object.Instantiate<ListingEntry>(shop.ListingEntryPrefab, shop.ListingContainer);
            if (newEntry == null) return false;

            newEntry.Initialize(listing);
            var capturedShop = shop;
            newEntry.onQuantityChanged?.AddListener((UnityAction)(() =>
            {
                if (capturedShop == null) return;
                capturedShop.RefreshCart();
                capturedShop.RefreshOrderButton();
            }));
            entries.Add(newEntry);

            var selectable = FindComponentInChildren<UISelectable>(newEntry, true);
            if (selectable != null && shop._entriesPanel != null)
                shop._entriesPanel.AddSelectable(selectable);

            shop.RefreshShop();
            LogMsg($"Added Pure Ephedrine to Delivery App shop '{shop.MatchingShop?.ShopName}'.");
            return true;
        }

        // Ensures suppliers selling vanilla Pseudo (Shirley Watts) also offer Pure Ephedrine via Messages dead drops.
        private static bool TryInjectPristinePseudoIntoSuppliers(bool allowHeapFallback = false)
        {
            if (PristinePseudo == null) return false;
            try
            {
                bool syncedAny = false;
                var npcRegistry = NPCManager.NPCRegistry;
                if (npcRegistry != null && npcRegistry.Count > 0)
                {
                    for (int i = 0; i < npcRegistry.Count; i++)
                    {
                        if (TryCast(npcRegistry[i], out Supplier s) && TryInjectPristinePseudoIntoSupplierData(s.SupplierData))
                            syncedAny = true;
                    }
                    if (syncedAny || !allowHeapFallback)
                        return syncedAny;
                }

                var suppliers = FindAllLoadedObjects<Supplier>();
                for (int i = 0; i < suppliers.Length; i++)
                {
                    var s = suppliers[i];
                    if (s != null && s.gameObject.scene.IsValid() && TryInjectPristinePseudoIntoSupplierData(s.SupplierData))
                        syncedAny = true;
                }
                return syncedAny;
            }
            catch (Exception ex)
            {
                LogWarnOnce("supplier-sync", $"Syncing Pure Ephedrine into supplier dead-drop listings failed: {ex.Message}");
                return false;
            }
        }

        private static bool TryInjectPristinePseudoIntoSupplierData(SupplierNPCData data)
        {
            if (PristinePseudo == null || data == null || AwaitingHostConfig) return false;
            var listings = data.DeliveryShopListings;
            if (listings == null || listings.Length == 0) return false;

            bool sellsVanillaPseudo = false;
            for (int i = 0; i < listings.Length; i++)
            {
                var item = listings[i]?.Item;
                if (item == null) continue;
                if (string.Equals(item.ID, BlueSkyIds.PristinePseudo, StringComparison.OrdinalIgnoreCase))
                    return true;
                if (string.Equals(item.ID, BlueSkyIds.VanillaPseudo, StringComparison.OrdinalIgnoreCase))
                    sellsVanillaPseudo = true;
            }

            if (!sellsVanillaPseudo) return false;

            var updated = new Il2CppReferenceArray<PhoneShopInterface.Listing>(listings.Length + 1);
            for (int i = 0; i < listings.Length; i++)
                updated[i] = listings[i];
            updated[listings.Length] = new PhoneShopInterface.Listing(PristinePseudo);
            data.DeliveryShopListings = updated;
            if (!_modifiedSupplierDatas.Contains(data))
                _modifiedSupplierDatas.Add(data);
            LogMsg("Added Pure Ephedrine to supplier dead-drop phone listings.");
            return true;
        }
    }
}

