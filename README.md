<p align="center">
  <img src="assets/banners/00_banner.jpg" alt="Blue Sky Mod — Heavenly Methamphetamine" width="900" />
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-007ec6?style=flat" alt="License: GPLv3" /></a>
  <a href="https://github.com/J1gno"><img src="https://img.shields.io/badge/Author-J1gno-58c4ff?style=flat" alt="Author: J1gno" /></a>
  <a href="https://www.nexusmods.com/schedule1/mods/3235"><img src="https://img.shields.io/badge/Version-v1.9.7-f0b232?style=flat" alt="Version: v1.9.7" /></a>
  <img src="https://img.shields.io/badge/Game-Schedule%20I%200.4.9%20(IL2CPP)-2eb8a6?style=flat" alt="Game: Schedule I 0.4.9 (IL2CPP)" />
  <a href="https://melonwiki.xyz/#/?id=requirements"><img src="https://img.shields.io/badge/Loader-MelonLoader%200.7.5%2B-7ee0a8?style=flat" alt="Loader: MelonLoader 0.7.5+" /></a>
  <a href="https://www.nexusmods.com/schedule1/mods/1194"><img src="https://img.shields.io/badge/S1API-Forked%203.3.0%2B-3ab2f2?style=flat" alt="S1API: Forked 3.3.0+" /></a>
  <a href="https://www.nexusmods.com/schedule1/mods/3416"><img src="https://img.shields.io/badge/ModManagerPlus-Integrated-4f86f7?style=flat" alt="ModManagerPlus: Integrated" /></a>
</p>

# Blue Sky Mod (Schedule I)

A MelonLoader (IL2CPP) mod for **Schedule I** that adds a full **Blue Sky Meth** production chain, custom **99.1% Pure** effect, 14 real-time configurable settings with Host-only co-op sync, synced multiplayer held-item/avatar visuals, and a built-in save cleaner for safe mod uninstallation.

- **Author:** J1gno
- **Current Version:** `v1.9.7` ([Nexus Mods #3235](https://www.nexusmods.com/schedule1/mods/3235))
- **Target Branch:** Schedule I `0.4.9` IL2CPP (main Steam branch)
- **Dependencies:** [MelonLoader](https://melonwiki.xyz/#/?id=requirements) `0.7.5+`, [S1API (Forked)](https://www.nexusmods.com/schedule1/mods/1194) `3.3.0+` (`S1API.Il2Cpp.MelonLoader.dll` + `Plugins` + `UserLibs`), and [ModManagerPlus](https://www.nexusmods.com/schedule1/mods/3416) (recommended for custom tabbed UI, live sliders, updates, and one-click safe uninstall — integrated via soft reflection with zero hard DLL dependency; [Mod Manager - Phone App](https://www.nexusmods.com/schedule1/mods/397) is also supported via `MelonPreferences`)

---

## Features

- **Pure Ephedrine (`pseudo_pristine`):** Heavenly-quality precursor sold alongside vanilla Pseudo (Standard build inherits vanilla Pseudo's unlock rank; Instant Unlock build removes the rank gate).
- **Liquid Meth (Blue) (`liquid_meth_blue`):** Crafted at the Chemistry Station (`Blue Meth` recipe: Pure Ephedrine + Acid + Phosphorus).
- **Blue Sky Meth (`meth_bluesky`):** Baked from Liquid Meth (Blue) in the Lab Oven with blue crystal shards, custom shatter particles, packaged icons, and synced third-person visuals (unpackaged, baggie, jar, and brick).
- **`99.1% Pure` Effect (`bluesky_purity`):** Custom effect that vanilla mixes cannot roll. Mixes made from Blue Sky always keep it and inherit its value bonus (+35%) and addictiveness (100%), both configurable. Applies player/NPC visuals and speed effects cleanly across singleplayer and multiplayer.
- **14 Live, Real-Time Configurable Settings:** All balance settings (pricing, price multiplier, mix base price, Pure Ephedrine price, `99.1% Pure` value bonus, stack limit, Lab Oven crystal yield capped at `20` to always fit the output slot, cook time, addictiveness, player speed/FOV/camera shake/visual FX intensity, and NPC walk speed) update live in-game via **ModManagerPlus**, **Mod Manager - Phone App**, or `UserData/MelonPreferences.cfg`. Asking prices stay within Schedule I's `$999` cap and automatically follow config edits (including changes made on the Main Menu).
- **Host-Controlled Co-op:** The host's balance settings and build variant (Standard / Instant Unlock) sync to every player through the Steam lobby, and only the host can change them. Every player needs the same mod version; until the host's settings arrive, clients can't buy Pure Ephedrine, and the host gets an on-screen hint when a player has no Blue Sky Mod or a different version.
- **8-Language Localization:** Automatically follows Schedule I's active language (EN, ES, FR, DE, IT, PT, JA, ZH).
- **Fast Loading & ModManagerPlus Integration:** Uses native `NPCRegistry` / `OwnedProperties` lookups and direct packaged icon rendering for fast save loads, and integrates with [ModManagerPlus](https://www.nexusmods.com/schedule1/mods/3416) for a tabbed settings page, live status, feature health/repair, update checks, balance reset, and one-click mid-save uninstallation (`Uninstall From Current Save` / `Uninstall On Next Load`), with `bluesky_uninstall` in the console kept as a fallback. Always backs up the save to `UserData/BlueSkyMod_Backups/` before scrubbing.

---

## Building From Source

### Prerequisites

1. **Schedule I** (IL2CPP Steam version) with **MelonLoader** and **[S1API (Forked)](https://www.nexusmods.com/schedule1/mods/1194)** installed (launch the game once so MelonLoader generates `MelonLoader\Il2CppAssemblies\*.dll`).
2. **.NET 6 SDK** (for building the mod DLLs) and **.NET 8 SDK** (optional, for running the standalone `SaveCleanerTests`).

### Configure Your Game Path

By default, `Directory.Build.props` points to `C:\Program Files (x86)\Steam\steamapps\common\Schedule I`.

If your game is installed elsewhere, pick any one of these options (no tracked files need to be edited):

1. **Recommended (local override file):** Copy `Directory.Build.props.user.example` to `Directory.Build.props.user` (gitignored) and set `<ScheduleIPath>`.
2. **Environment variable:** Set `SCHEDULE_I_PATH` to your Schedule I folder.
3. **CLI flag:** Pass `-p:ScheduleIPath="D:\SteamLibrary\steamapps\common\Schedule I"` to `dotnet build`.

To build without copying the DLL into your game's `Mods` folder, set `<CopyToMods>false</CopyToMods>` or pass `-p:CopyToMods=false`.

### Build Commands

```bash
# Standard build (outputs bin/Release/net6.0/BlueSkyMod.dll)
dotnet build BlueSkyMod.csproj -c Release

# Instant Unlock build (outputs bin/Release/net6.0/BlueSkyMod_InstantUnlock.dll)
dotnet build BlueSkyMod_InstantUnlock.csproj -c Release

# Run standalone save-cleaner unit tests
dotnet run --project Tests/BlueSkySaveCleaner.Tests.csproj -c Release
```

VS Code users can also run the preconfigured tasks in `.vscode/tasks.json` (`build standard`, `build instant unlock`, `build all`, `run tests`).

---

## Modding & Customization Map ("Where to Edit")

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

---

## Project Architecture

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

---

## Safe Uninstallation (For Players & Testers)

- **Via ModManagerPlus (Recommended — Host / Singleplayer):**
  - **While loaded in a save:** Open ModManagerPlus → **Blue Sky Mod** → click **`Uninstall From Current Save`** and confirm. It saves progress, backs up to `UserData/BlueSkyMod_Backups/`, scrubs all Blue Sky Mod data, and returns to the Main Menu.
  - **From the Main Menu:** Open ModManagerPlus → **Blue Sky Mod** → enable **`Uninstall On Next Load`** → load the save once.
  - After either finishes, disable **Blue Sky Mod** in ModManagerPlus or close the game and delete `BlueSkyMod.dll`. *(Do not simply toggle Blue Sky Mod off in ModManagerPlus before running one of the uninstall steps above, or existing Blue Sky items/mixes will remain in the save.)*
- **Console Fallback (without ModManagerPlus):** Open the developer console (`~`) while loaded in your save and run `bluesky_uninstall`, or set `UninstallOnNextLoad = true` under `[BlueSkyMod]` in `UserData/MelonPreferences.cfg` before loading.

In multiplayer, the **host** runs the uninstall step first, then both host and clients disable/remove the DLL.

If some save files could not be cleaned, the final message says how many: keep the mod installed and check `MelonLoader/Latest.log`. Restoring a backup or starting a new game in a cleaned slot turns the mod back on for it.

The mod stores a small `BlueSkyMod.cfg` in the save folder (the settings its asking prices were last matched to). Uninstalling removes it.

---

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for development guidelines, multiplayer safety rules, and testing requirements.

## License

This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)** — see [LICENSE](LICENSE) for details. Any forks or derivative mods distributed publicly must remain open source under GPL-3.0.
