# GUNS Config Center · Player Edition

[简体中文](./README.md) · **English**

Choose your starting loadout, customize each of the 11 weapons, and take on larger zombie hordes in the **offline single-player campaign** of *Guns, Gore and Cannoli 2*. The tool finds your Steam installation automatically and opens a local control panel in your browser.

**[Download v2.3.0 · Windows x64](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.3.0/GunsPlayer-v2.3.0-win-x64.zip)** · [Releases and checksums](https://github.com/codexyd123/guns-config-center-player/releases) · [Bilingual guide](源码/使用说明.txt)

![English Config Center with all 11 weapons in the sidebar, machine gun skin previews, and sliders for damage and fire rate](docs/screenshots/weapons-en.png)

*The MG42 is shown with its default M249 skin. The game folder is an example.*

[Quick start](#quick-start) · [Features and example](#features) · [Backup and restore](#backup-and-compatibility) · [FAQ](#faq) · [Build and test](#build-from-source) · [Feedback and licensing](#feedback-and-licensing)

## Downloads and requirements

This unofficial tool requires **Windows 10 or 11 (x64)** and a compatible Steam installation of the game. The package excludes the game, original preview images, and player backups. The interface supports English and Simplified Chinese.

**Switching languages** — Choose **English** or **中文** at the top right. The current page, skin and unsaved edits stay in place. The first launch uses Simplified Chinese for browsers set to Chinese and English otherwise. The app remembers your choice in `ui-language.txt` next to the executable. Switching languages leaves your game and weapon preset untouched.

| Edition | What you get |
| --- | --- |
| [Player Edition 2.3.0](https://github.com/codexyd123/guns-config-center-player/releases/tag/v2.3.0) | English and Chinese UI, weapon settings, gameplay modes, custom skins, matching ammo effects, and previews. Recommended for most players. |
| [Basic Edition 2.1.0](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.1.0/GunsPlayer-v2.1.0-win-x64.zip) | Chinese interface only. Weapon settings and gameplay modes without custom artwork. |

Download the file ending in `win-x64.zip`. It includes the runtime, so you can run it without installing .NET, Git, or Python. GitHub's **Source code** archives are for developers. If you try both editions, extract them into separate folders and keep their configuration files separate.

The release packages are unsigned. To verify the download, run the following PowerShell command in the folder containing the ZIP. Compare the hash with the value in the matching `.zip.sha256` file on the same release page.

```powershell
Get-FileHash -Algorithm SHA256 .\GunsPlayer-v2.3.0-win-x64.zip
```

## Quick start

**Review the preset before applying it.** The default preset in v2.3.0 starts you with all 11 weapons and the MG42 in hand. Every weapon has unlimited reserve ammo and deals double damage. The MG42 uses the M249 skin by default.

1. **Close the game.** Extract the entire ZIP to a new folder you can write to, outside the game directory.
2. **Double-click `GunsPlayer.exe`.** Check the game path in the lower left of the browser window. If the tool cannot find the game, click **Refresh status** or **Select game folder** and choose the folder containing `ggc2.exe`.
3. **Choose a weapon** in the sidebar and adjust its stats and appearance. Click **Save** to store your preset locally in `枪械配置.json`. Opening the tool, browsing the settings, and saving a preset leave the game files unchanged.
4. **Apply and play.** Click **Apply settings**, then click **Apply settings** again to confirm. Launch the offline campaign from Steam. To receive your starting weapons, begin a new game or start at the warehouse in the first level. Resuming an existing save keeps its current weapons.

**Restore the original game before playing online, updating the game, or switching mods.** Skins can appear in other modes. Close the game, click **Original** at the top, then **Restore original**. The tool keeps your preset and never reads or changes your save files.

## Features

| Panel | What you can change |
| --- | --- |
| 11 weapons | Starting inventory, unlimited reserve ammo, reloads, magazine capacity, damage, fire rate, penetration, knockback, health on kill, and headshot slow motion. Options vary by weapon. |
| Appearance | Custom skins, some with matching bullets and casings. Single and dual pistols share skins. The original look and some machine gun skins display a model name in place of a preview. |
| General | Starting weapon in hand, health on melee kills, slow motion speed, duration, and cooldown. You can also view recent configuration changes. |
| Gameplay | Horde size, enemy speed, health, and the active enemy cap, plus the kill streak window and three reward thresholds. Both modes are disabled by default. You can enable either or both. |

### Start with the MG42 and triple the horde

1. Select **Machine gun** and enable **Start with this weapon**. Under **General → Starting weapon**, choose **Machine gun**. For the original MG42 look, choose **Original skin** under **Appearance**.
2. In **Gameplay → Horde mode**, turn on **Enable hordes**. The default settings triple the enemy count, increase speed to 1.2×, keep health at 1×, and cap active enemies at 40. If the game stutters, lower the enemy count and the cap.
3. Under **Kill streak rewards**, turn on **Enable kill streaks**. By default, you have 3 seconds to land the next kill. At 5 kills, your fire rate rises to 1.5× until the streak ends. Slow motion triggers every 10 kills, and an explosion goes off around you every 20 kills. Set a threshold to 0 to disable that reward.
4. Click **Apply settings**, confirm, and start at the warehouse in the first level.

![Gameplay settings with triple the enemies, a cap of 40, and kill streak rewards at 5, 10 and 20 kills](docs/screenshots/gameplay-en.png)

## Backup and compatibility

The first time you apply settings, the tool verifies the original `Assembly-CSharp.dll` and saves a backup at `ggc2_Data\Managed\ggc2-player-stock.bak` inside the game directory. Each subsequent application rebuilds the modified assembly from that verified backup. Skins use reversible patches. Keep the backup and use only one modding tool at a time.

The **supported original `Assembly-CSharp.dll`** has the SHA-256 hash below. To verify the player ZIP, use its separate `.zip.sha256` file.

```text
6BB6AFE1EFD15EF87E1692E38532DAF8B5C7F463DEB343E32CCFADEA2C228CCB
```

If the game files, assets, or backup fail validation, the tool stops before applying changes. If you previously used another mod, restore the original files with that tool first. For missing game files, back up other mods and use **Properties → Installed Files → Verify integrity of game files** in Steam. Verification may remove other modifications. If the game version is still unsupported, wait for a compatible release.

## FAQ

**Why did my settings have no effect?**

Check the game path in the lower left, close the game, then click **Apply settings** and confirm. **Save** only saves the preset. Starting weapons also require a new game or a fresh start at the first warehouse.

**Why is magazine capacity unavailable?**

Turn off **No reload** to adjust **Magazine**. The machine gun and flamethrower normally skip reloads, but you can give them a magazine.

**Can I copy one weapon's settings to the others?**

Select the weapon and click **Copy to all weapons → Copy values**. Each weapon keeps its skin. Some settings depend on the weapon type. Review the changes and click **Apply settings**.

**How do I share a preset?**

The control panel listens only on the loopback interface. The tool keeps settings, manually selected paths, and configuration history next to the executable. Choose **Export ZIP** to share the current preset. The export excludes language preferences, game files, local game paths, saves, and the original backup.

## Build from source

Install the .NET 10 SDK and PowerShell 7 on Windows x64. Run these commands from the repository root. The first build restores Mono.Cecil from NuGet. You can build the player ZIP and test game detection and language switching without a copy of the game.

```powershell
.\build-player.ps1
dotnet run --project .\验证\Tests.csproj -c Release -- finder
dotnet run --project .\验证\Tests.csproj -c Release -- language
```

The [build script](build-player.ps1) produces a ZIP with the default settings and a `.zip.sha256` file in `dist`. It checks the archive contents and the executable's hash. The repository includes the web interface, skin patches, ammo assets, and the compiled gameplay module. The `finder` test checks game detection. The `language` test checks persistence, translated messages and the contents of exports.

### Test applying and restoring settings

This test requires a compatible, unmodified game installation. Set the first line to your game directory. The test build copies the original assembly into its output folder. The tests use a temporary game copy to check backups, repeated application, gameplay modes, exports, rejection of modified inputs, and restoration. They do not launch the game.

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Guns, Gore and Cannoli 2'
$stock = Join-Path $game 'ggc2_Data\Managed\Assembly-CSharp.dll'
dotnet build .\验证\Tests.csproj -c Release "-p:StockAssembly=$stock"
dotnet .\验证\bin\Release\net10.0\GunsTests.dll player --game $game
```

### Rebuild the gameplay module

Only run this step after editing [Modes.cs](Engine/玩法/Modes.cs). The [module build script](Engine/玩法/build-modes.ps1) uses the Windows .NET Framework 3.5 compiler and the game's `Managed` directory. Adjust the first line for your installation.

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Guns, Gore and Cannoli 2'
.\Engine\玩法\build-modes.ps1 -Managed (Join-Path $game 'ggc2_Data\Managed')
.\build-player.ps1
```

## Feedback and licensing

Please report problems in [Issues](https://github.com/codexyd123/guns-config-center-player/issues) with the tool version, steps to reproduce, and the exact message. Redact local paths and leave out game files, backups, and saves.

- The original code and documentation use the [MIT License](LICENSE.txt).
- Artwork (including the art shown in screenshots), icons, skin patches (`looks.bin`), and ammo assets (`bullets.bin`) are for use only with this tool and fall outside the MIT grant.
- Third-party components retain [their own licenses](THIRD-PARTY-NOTICES.txt). The game and its original assets belong to their respective owners.

[简体中文](./README.md) · **English**
