# GUNS 配置中心 · 玩家版

《枪，血，意大利黑手党 2》（Guns, Gore and Cannoli 2）的非官方离线单人配置工具。适用于已安装兼容 Steam 版游戏的 Windows 10 / 11 x64 电脑。

**GUNS Config Center (Player Edition)** is an unofficial tool for the offline single-player campaign in *Guns, Gore and Cannoli 2*. Choose your starting loadout, tune damage and fire rate for each of the 11 weapons, and try custom skins with matching ammo effects. You can also adjust the size of zombie hordes and set rewards for kill streaks.

**[下载玩家版 / Download v2.1.1 · Windows x64](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.1.1/GunsPlayer-v2.1.1-win-x64.zip)** · [English quick start](#english-quick-start) · [版本与校验文件 / Releases and checksums](https://github.com/codexyd123/guns-config-center-player/releases/latest) · [使用说明](源码/使用说明.txt)

从发行页选择 `GunsPlayer-v2.1.1-win-x64.zip`。GitHub 自动生成的 Source code 压缩包面向开发者。玩家包自带运行环境，不需要安装 .NET、Git 或 Python。

也可以下载[不含美术资源的基础版 2.1.0](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.1.0/GunsPlayer-v2.1.0-win-x64.zip)。两个版本任选一个，首次使用时请分别解压，不要混用配置文件。

## 第一次使用

1. 退出游戏，将整个 ZIP 解压到一个可写的新文件夹。双击 **GunsPlayer.exe**，默认浏览器会打开本机配置页。
2. 核对左下角的游戏目录。程序会自动查找 Steam 库。若没找到，点刷新或选择包含 `ggc2.exe` 的文件夹。
3. 选一把枪调整数值和外观。点“保存”只保存预设，点 **应用配置** 并确认后才会写入游戏。完成后从 Steam 启动离线单人战役。
4. 退出游戏后，点 **原版** 即可还原。更换工具、联机或游戏更新前请先还原。外观改动会影响其他模式的画面。

打开工具不会自动改动游戏。程序不读取或修改个人存档。开局枪械在新游戏或第一关仓库起点发放，继续旧存档时沿用已有枪械。

## 可以调整什么

| 页面 | 可调内容 |
| --- | --- |
| 11 种枪械 | 开局携带、无限备弹、免换弹、弹夹容量、攻击倍率、射速、穿透、击退、击杀回血、爆头慢动作 |
| 外观 | 自制皮肤与配套子弹、弹壳。单手枪与双枪共用外观。原版和部分机枪外观以型号标识代替预览 |
| 通用设置 | 开局手持、近战回血、慢动作参数、切换记录 |
| 玩法 | 尸潮数量、速度、血量、同屏上限，以及连杀间隔和三档奖励。两种模式默认关闭 |

## 备份与兼容性

首次应用时，工具会校验玩家本机的原版程序，将它备份到游戏目录中的 `ggc2_Data\Managed\ggc2-player-stock.bak`。之后从已验证的原版备份重新生成配置。外观通过可逆差异数据切换。程序、资源或备份不匹配时会停止写入。请保留备份，不要同时运行其他修改工具。

- 已经用过其他版本或模组时，请先用原工具还原，再打开玩家版。
- 原版文件缺失时，先保留其他模组的备份，再在 Steam 的“属性 → 已安装文件”验证游戏文件完整性。验证可能移除其他修改。仍不兼容时请等待适配。
- 本版本支持的原版 `Assembly-CSharp.dll` 的 SHA-256 为 `6BB6AFE1EFD15EF87E1692E38532DAF8B5C7F463DEB343E32CCFADEA2C228CCB`。工具没有附带原版游戏、原版预览图或玩家备份。
- 发行包未做代码签名。请从本项目的发行页下载，并用同名 `.sha256` 文件核对下载内容。
- 页面只监听本机回环地址。个人配置、手动选择的路径和切换记录位于程序旁边。使用“导出便携包”可以分享预设，包内不会带走游戏文件或个人路径。

## 从源码构建

在 Windows x64 上安装 .NET 10 SDK 和 PowerShell 7，在仓库根目录运行下面的命令。首次构建需从 NuGet 还原 Mono.Cecil。无需提供商业游戏文件即可编译和运行目录识别测试。

```powershell
.\build-player.ps1
dotnet run --project .\验证\Tests.csproj -c Release -- finder
```

`dist` 下会生成玩家版 ZIP 和 SHA-256 校验文件。前端、原创建模的外观差异数据、弹药资源以及项目自身的玩法模块已随源码提供。玩法模块来自 [Modes.cs](Engine/玩法/Modes.cs)。修改该文件后，使用 [build-modes.ps1](Engine/玩法/build-modes.ps1) 和本机游戏的 Managed 目录重新编译。该步骤使用 Windows 的 .NET Framework 3.5 编译器。

有兼容的本地原版游戏时，可在临时副本上测试应用、重复应用、备份、异常拒绝和还原。将第一行改为游戏目录。测试仅复制所需文件，不启动游戏。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Guns, Gore and Cannoli 2'
$stock = Join-Path $game 'ggc2_Data\Managed\Assembly-CSharp.dll'
dotnet build .\验证\Tests.csproj -c Release "-p:StockAssembly=$stock"
dotnet .\验证\bin\Release\net10.0\GunsTests.dll player --game $game
```

## 反馈与许可

遇到问题请在 [Issues](https://github.com/codexyd123/guns-config-center-player/issues) 留下工具版本、操作步骤和提示文字，遮住本机路径，无需上传游戏、备份或存档。

原创代码和文档使用 [MIT 许可](LICENSE.txt)。自制美术、皮肤差异数据和子弹资源仅供本工具使用。第三方组件遵循[各自的许可](THIRD-PARTY-NOTICES.txt)。游戏及原版素材归各自权利人所有。

## English quick start

You'll need **Windows 10 or 11 (x64)** and a compatible Steam installation of *Guns, Gore and Cannoli 2*. The player ZIP includes the runtime. The interface is in Chinese, so the steps below include the button labels you'll see on screen.

1. **Unpack the tool.** Close the game. Download `GunsPlayer-v2.1.1-win-x64.zip` from the [release page](https://github.com/codexyd123/guns-config-center-player/releases/tag/v2.1.1) and extract the entire ZIP to a new writable folder outside the game directory.
2. **Find the game.** Double-click `GunsPlayer.exe` to open the local configuration page in your browser. Check the Steam path in the lower left. If detection fails, click **选择游戏文件夹** (Select game folder) and choose the folder containing `ggc2.exe`.
3. **Customize your campaign.** Select a weapon to change its stats and appearance. Under **玩法** (Gameplay), you can enable Horde Mode and Kill Streak Rewards. Both are off by default.
4. **Apply and play.** Click **保存** (Save) to store a local preset. To update the game files, click **应用配置** (Apply settings) and select **应用配置** again to confirm. Launch the offline campaign from Steam. To get your starting weapons, start a new game or begin at the warehouse in the first level.

**Restore the original game** before playing online, updating the game, or switching mods. Skins can appear in other modes. Close the game, click **原版** (Original), then confirm with **还原原版** (Restore). Keep the backup the tool creates when you first apply settings. The tool leaves your save files untouched.

The original code and documentation use the [MIT License](LICENSE.txt). Custom artwork, skin patches, and ammo assets are for use only with this tool.
