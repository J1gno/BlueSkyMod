<div align="center">

![Blue Sky Meth: 99.1% pure, full production chain, custom effects and multiplayer](assets/banners/00_banner.jpg)

# Blue Sky Mod

**Cook 99.1% pure blue meth in Schedule I.**<br>
Buy Pure Ephedrine, cook it, bake it, then sell it or mix it.

[![Version](https://img.shields.io/badge/dynamic/regex?url=https%3A%2F%2Fraw.githubusercontent.com%2FJ1gno%2FBlueSkyMod%2Fmain%2FMain.cs&search=ModVersion%20%3D%20%22%28%5B%5E%22%5D%2B%29%22&replace=%241&label=version&color=4580b0)](https://www.nexusmods.com/schedule1/mods/3235?tab=files)
[![Schedule I 0.4.9 (Il2Cpp)](https://img.shields.io/badge/Schedule%20I-0.4.9%20%28Il2Cpp%29-5a9e3d)](https://store.steampowered.com/app/3164500/Schedule_I/)
[![MelonLoader 0.7.5+](https://img.shields.io/badge/MelonLoader-0.7.5%2B-d9534f)](https://melonwiki.xyz/)
[![S1API Forked 3.3.0+](https://img.shields.io/badge/S1API%20%28Forked%29-3.3.0%2B-8a63d2)](https://www.nexusmods.com/schedule1/mods/1194)<br>
[![License](https://img.shields.io/github/license/J1gno/BlueSkyMod?color=blue)](LICENSE)
[![Last commit](https://img.shields.io/github/last-commit/J1gno/BlueSkyMod)](https://github.com/J1gno/BlueSkyMod/commits/main)
[![Open issues](https://img.shields.io/github/issues/J1gno/BlueSkyMod)](https://github.com/J1gno/BlueSkyMod/issues)

**[Download on Nexus Mods](https://www.nexusmods.com/schedule1/mods/3235)**

[Features](#features) · [How to cook it](#how-to-cook-it) · [Install](#install) · [Settings](#settings) · [Good to know](#good-to-know) · [Uninstall](#uninstall) · [Building](#building) · [Credits](#credits)

</div>

> [!NOTE]
> Based on the original Blue Sky Meth mod by **VladXana**, which is no longer updated, and rebuilt for the current version of the game.

## Features

- **A full production chain.** Pure Ephedrine, Liquid Meth (Blue) and Blue Sky Meth, with their own icons, blue crystals and shatter effects.
- **The 99.1% Pure effect.** Normal meth mixes can't roll it. Mixes made from Blue Sky always keep it, with +35% value and 100% addictiveness.
- **You feel it.** Faster movement, full stamina, a wider view and icy-blue eyes. Customers get the eyes and the speed too.
- **14 settings** that change in game right away, with no restart.
- **Works in co-op.** The host's settings apply to everyone, and only the host can change them.
- **Follows the game's language:** English, Spanish, French, German, Italian, Portuguese (Brazil), Japanese and Chinese (Simplified).
- **Clean uninstall.** The mod backs up your save, then removes its items, recipes and mixes from it.

## How to cook it

| Step | Where | What you do |
|:---:|---|---|
| 1 | Shirley Watts | Buy **Pure Ephedrine** in person, in the Delivery App or by dead drop. |
| 2 | Chemistry Station | Cook 1 Pure Ephedrine + 1 Acid + 1 Phosphorus into **Liquid Meth (Blue)**. |
| 3 | Lab Oven | Bake it into 10 **Blue Sky Meth**. |
| 4 | Your choice | Package it in baggies, jars or bricks, or mix it into your own strains. |

## Install

1. Install [MelonLoader](https://melonwiki.xyz/) 0.7.5 or newer and [S1API (Forked)](https://www.nexusmods.com/schedule1/mods/1194) 3.3.0 or newer.
2. Download **one** version from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/3235?tab=files):
   - **Standard:** Pure Ephedrine unlocks at the same rank as normal Pseudo.
   - **Instant Unlock:** no rank needed.
3. Extract the `Mods` folder into your Schedule I folder, where `Schedule I.exe` is.

## Settings

Change them in [ModManagerPlus](https://www.nexusmods.com/schedule1/mods/3416) (recommended), [Mod Manager - Phone App](https://www.nexusmods.com/schedule1/mods/397) or `UserData/MelonPreferences.cfg`. Both managers are optional.

<details>
<summary><b>Show all 14 settings</b></summary>

| Setting | Default | Range | What it does |
|---|:---:|:---:|---|
| Blue Sky Base Price | $450 | 50–5000 | Market value of Blue Sky Meth. |
| Blue Sky Price Multiplier | 1 | 0.1–10 | Multiplies the Blue Sky and mix base prices. |
| Blue Sky Mix Base Price | $340 | 50–5000 | Starting price of mixes made from Blue Sky. |
| Pure Ephedrine Price | $150 | 10–2000 | What you pay Shirley. |
| 99.1% Pure Value Bonus | 0.35 | 0–5 | Extra value the effect adds to mixes (0.35 = +35%). |
| Pure Ephedrine Stack Limit | 50 | 1–200 | How many fit in one inventory slot. |
| Lab Oven Yield | 10 | 1–20 | Blue Sky Meth per oven batch. |
| Chemistry Station Cook Time | 300 | 10–1440 | In-game minutes to cook Liquid Meth (Blue). |
| Blue Sky Addictiveness | 1 | 0–1 | 1 = 100%. |
| Player Speed Multiplier | 1.35 | 1–3 | Your speed while high (1.35 = +35%). |
| Player FOV Boost | 10 | 0–35 | Extra field of view while high. |
| Player Hit Camera Shake | 0.28 | 0–1 | Camera shake when you take a hit. |
| Player Visual FX Intensity | 1 | 0–2 | Strength of the color and glow effects. 0 turns them off. |
| NPC Walk Speed Multiplier | 1.85 | 1–3 | Customer walking speed while high. |

</details>

## Good to know

- **Co-op:** every player needs the same version of the mod. The host sees a message if someone doesn't have it. Two-player sessions haven't been fully tested on 0.4.9, so please [report problems](https://github.com/J1gno/BlueSkyMod/issues).
- **Prices:** the game doesn't allow asking prices above $999. Prices you set by hand stay as they are when you change the settings.
- **Mono:** the "alternate" version of the game is not supported.
- **Reporting a problem:** please attach `MelonLoader/Latest.log` from your Schedule I folder.

## Uninstall

> [!IMPORTANT]
> Clean your save **before** you delete or turn off the mod, or Blue Sky items will stay in it. In co-op, the host does this.

1. Finish any deals and cooks that use Blue Sky, then load your save.
2. Open ModManagerPlus, choose **Blue Sky Mod** and press **Uninstall From Current Save**. Without ModManagerPlus, open the console (`~`) and run `bluesky_uninstall`.
3. When you are back at the main menu, close the game and delete the Blue Sky DLL from `Mods`.

A backup of your save is kept in `UserData/BlueSkyMod_Backups`. If the last message says some files couldn't be cleaned, keep the mod installed and check `MelonLoader/Latest.log`.

## Building

You need the .NET 6 SDK or newer, and the game with MelonLoader and S1API installed and started once.

```powershell
dotnet build -c Release BlueSkyMod.csproj
```

This also copies the DLL into the game's `Mods` folder. For the other version, build `BlueSkyMod_InstantUnlock.csproj`, and keep only one of the two DLLs in `Mods`.

| Option | Use it when |
|---|---|
| `-p:CopyToMods=false` | you don't want the DLL copied |
| `-p:ScheduleIPath="D:\..."` | the game is installed somewhere else |

`dotnet run --project Tests` checks the save cleaner, translations and settings (needs .NET 8).

Want to change something? [CONTRIBUTING.md](CONTRIBUTING.md) shows which file does what.

## Credits

- **Original mod and idea:** VladXana
- **This version:** [J1gno](https://github.com/J1gno)
- **Tools:** [MelonLoader](https://melonwiki.xyz/), [S1API (Forked)](https://github.com/ifBars/S1API) and [ModManagerPlus](https://www.nexusmods.com/schedule1/mods/3416)

## License

[GPL-3.0](LICENSE). If you share your own version, keep it open source under the same license and credit J1gno.
