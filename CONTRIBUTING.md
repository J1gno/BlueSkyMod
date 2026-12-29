# Contributing to Blue Sky Mod

Thanks for your interest in improving or forking Blue Sky Mod!

## Development Setup

1. Clone the repository.
2. Copy `Directory.Build.props.user.example` to `Directory.Build.props.user` and set `<ScheduleIPath>` to your Schedule I installation folder (if it differs from the default Steam path).
3. Verify both mod variants and the test suite build cleanly:
   ```bash
   dotnet build BlueSkyMod.csproj -c Release
   dotnet build BlueSkyMod_InstantUnlock.csproj -c Release
   dotnet run --project Tests/BlueSkySaveCleaner.Tests.csproj -c Release
   ```

## Where to Edit

Quick reference for the main places to customize values, items, visuals, or hooks:

| What you want to change | File | Section / Method |
|---|---|---|
| Mod name, author, version, Nexus ID | `Main.cs` | Assembly attributes & `ModVersion` |
| MelonPreferences & live balance config (14 sliders + MP sync) | `BlueSkyConfig.cs` / `BlueSkyConfigValues.cs` | `InitConfigPreferences` / `Defaults` |
| Harmony patches (e.g. after a game update) | `Main.cs` | `OnInitializeMelon` (`TryPatch` calls) |
| Item IDs, effect ID, recipe IDs | `BlueSkySaveCleaner.cs` | `BlueSkyIds`, `ModTokens`, `IsBaseModItemId` / `IsModEffectId` / `IsModRecipeId` |
| Pure Ephedrine rank unlock & station item | `ItemDefinitions.cs` | `CreatePristinePseudo` |
| Liquid Meth (Blue) & Lab Oven yield (`ProductQuantity`) | `ItemDefinitions.cs` | `CreateLiquidBlue` |
| Blue Sky Meth name, crystal material & appearance | `ItemDefinitions.cs` | `CreateBlueSky` |
| `99.1% Pure` effect name, description, tier, value bonus | `ItemDefinitions.cs` | `GetOrCreateBlueSkyEffect` |
| Player consumption effects (speed, FoV, camera shake, post-FX) | `ItemDefinitions.cs` | `ApplyBlueSkyToNativePlayer` |
| NPC consumption effects (eyes, emotion, VO, walk speed) | `ItemDefinitions.cs` | `ApplyBlueSkyToNativeNpc` |
| Chemistry Station recipe title, ingredients, cook time | `ItemDefinitions.cs` | `CreateAndRegisterRecipes` |
| Shop / supplier stock & delivery settings | `ItemDefinitions.cs` | `TryInjectPristinePseudoIntoShops` |
| Color palette (pills, liquid, crystals, eyes, particles) | `VisualsAndAvatars.cs` | Color constants (`BlueLiquidColor`, `CyanCrystalColor`, etc.) |
| Lab Oven shatter particles & shard visuals | `StationInjection.cs` | `LabOven_Shatter_Patch` |
| Localized item/effect/recipe strings | `BlueSkyLocalization.cs` | `Strings` table & `Resolve()` |
| ModManagerPlus UI page, status & health hooks | `ModManagerPlusCompat.cs` | `RegisterModManagerPlus` / `UpdateModManagerPlusStatus` |
| Uninstall backup folder location | `UninstallWorkflow.cs` | `GetBackupRoot` |


## Project Layout

```text
├── Main.cs                        # Entry point, lifecycle hooks, Harmony patch wiring, IL2CPP helpers
├── ItemDefinitions.cs             # Custom items, '99.1% Pure' effect, recipes, shop injection
├── StationInjection.cs            # Chemistry Station UI, MP RPC safety nets, Lab Oven shatter visuals
├── VisualsAndAvatars.cs           # Palette, runtime icon tinting, stored/held/MP avatar visuals
├── BlueSkyLocalization.cs         # 8-language localization synced with Schedule I
├── BlueSkyConfigValues.cs         # Pure-C# config defaults, ranges, clamping & Steam Lobby wire codec
├── BlueSkyConfig.cs               # Real-time MelonPreferences sliders & Host-only Steam Lobby MP sync
├── ModManagerPlusCompat.cs        # Soft-reflection ModManagerPlus integration (UI tabs, status, health, uninstall)
├── UninstallWorkflow.cs           # Safe mid-save uninstall workflow (`Uninstall From Current Save`, `UninstallOnNextLoad`, `bluesky_uninstall`)
├── BlueSkySaveCleaner.cs          # Pure-C# ID registry (`BlueSkyIds`) & JSON save scrubber
├── Tests/
│   ├── BlueSkySaveCleaner.Tests.csproj
│   └── SaveCleanerTests.cs        # Automated tests for save scrubbing, localization & config/lobby codec
├── assets/
│   └── banners/                   # Hero & section banner artwork for the README and Nexus Mods page
├── Directory.Build.props          # Shared build config & ScheduleIPath resolution
├── Directory.Build.props.user.example
├── BlueSkyMod.csproj              # Standard build
└── BlueSkyMod_InstantUnlock.csproj# Instant Unlock build (`INSTANT_UNLOCK`)
```

## Guidelines & Safety Checklist

### 1. Keep `BlueSkySaveCleaner` in Sync
- If you add or rename any custom item, effect, or recipe ID, update:
  - `BlueSkyIds`, `ModTokens`, `IsBaseModItemId`, `IsModEffectId`, and `IsModRecipeId` in `BlueSkySaveCleaner.cs`.
  - Regression test coverage in `Tests/SaveCleanerTests.cs`.
- Keep `BlueSkySaveCleaner.cs` free of Unity/IL2CPP dependencies so the test suite can always run standalone with `dotnet run`.

### 2. Preserve Multiplayer Safety
- **Host vs. Client authority:** Only mutate server-owned state (like `NPCSpeedController`) when `IsServerInitialized || !IsClientInitialized`.
- **Local vs. Remote players:** Guard camera, post-processing, and `PlayerMovement` overrides behind `if (target != Player.Local) return;`.
- **Late-joining clients & RPC timing:** Ensure any new custom items/recipes are registered before `ProductManager.OnStartClient` and protected in the relevant `RpcLogic___*` prefixes in `StationInjection.cs`.
- **Session cleanup:** Clear any new per-session static collections inside `Main.ResetLoadState()` so returning to the menu and loading another save/lobby never leaks state.

### 3. Pull Requests
- Keep changes focused and explain *why* (especially for Harmony patches or IL2CPP workarounds).
- Confirm both `BlueSkyMod.csproj` and `BlueSkyMod_InstantUnlock.csproj` compile with zero warnings and all `SaveCleanerTests` pass before opening a PR.
- By contributing, you agree that your contributions will be licensed under the repository's **GPL-3.0** license.
