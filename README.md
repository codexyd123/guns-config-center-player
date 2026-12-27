# GUNS 配置中心 · 玩家版

<a name="english-quick-start"></a>
**简体中文** · [English](./README.en.md)

为《枪，血，意大利黑手党 2》（Guns, Gore and Cannoli 2）的**离线单人战役**选择开局装备，单独调整 11 种枪械的属性和外观，或开启尸潮与连杀奖励。配置页面在本机浏览器中运行，工具会自动查找 Steam 游戏目录。

**[下载玩家版 v2.2.0 · Windows x64](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.2.0/GunsPlayer-v2.2.0-win-x64.zip)** · [发行记录与校验文件](https://github.com/codexyd123/guns-config-center-player/releases) · [随包中英文说明](源码/使用说明.txt)

![配置中心中文界面，左侧列出 11 种枪械，右侧可预览机枪皮肤、调整伤害和射速](docs/screenshots/weapons-zh-CN.png)

*图中的 MG42 使用默认的 M249 外观。游戏安装路径为示例。*

[第一次使用](#quick-start) · [功能与示例](#features) · [备份与还原](#backup-and-compatibility) · [常见问题](#faq) · [构建与测试](#build-from-source) · [反馈与许可](#feedback-and-licensing)

## 下载与运行环境

这是非官方工具，需要 **Windows 10 或 11（x64）** 和已安装的兼容 Steam 版游戏。工具不包含游戏本体、原版预览图或玩家备份。支持简体中文和英文。

**切换界面语言**　点击右上角的 **中文 / English** 即可切换。当前页面、皮肤和未保存的参数都会保留。首次启动时，中文浏览器显示简体中文，其他浏览器显示英文。手动选择后，工具会把偏好记在程序旁的 `ui-language.txt`，下次打开时自动使用。切换语言无需应用配置，也不会修改游戏文件。

| 版本 | 适用场景 |
| --- | --- |
| [玩家版 2.2.0](https://github.com/codexyd123/guns-config-center-player/releases/tag/v2.2.0) | 中英文界面，包含枪械设置、玩法、自制皮肤、配套弹药和预览图。推荐首次使用的玩家选择。 |
| [基础版 2.1.0](https://github.com/codexyd123/guns-config-center-player/releases/download/v2.1.0/GunsPlayer-v2.1.0-win-x64.zip) | 中文界面，提供枪械设置和玩法，不含自制美术资源。 |

下载名称以 `win-x64.zip` 结尾的玩家包，里面已包含运行环境，无需安装 .NET、Git 或 Python。GitHub 自动生成的 **Source code** 压缩包供开发者构建使用。两个版本任选其一。如果都要试，请分别解压，避免混用配置文件。

发行包未做代码签名。可在下载目录中运行以下 PowerShell 命令，将输出的哈希值与同一发行页上 `.zip.sha256` 文件中的值对照。

```powershell
Get-FileHash -Algorithm SHA256 .\GunsPlayer-v2.2.0-win-x64.zip
```

<a name="quick-start"></a>

## 第一次使用

**首次应用前请检查预设。** 玩家版 2.2.0 的默认预设让你开局携带全部 11 种枪械，手持 MG42。所有枪械均开启无限备弹，伤害设为 2 倍。MG42 默认使用 M249 外观。

1. **退出游戏。** 把完整 ZIP 解压到游戏目录之外、可以写入的新文件夹。
2. **双击 `GunsPlayer.exe`。** 默认浏览器会打开配置页。检查左下角的游戏路径，找不到时点 **刷新状态**，或点 **选择游戏文件夹**，选中包含 `ggc2.exe` 的文件夹。
3. **选枪并调整。** 在左侧选择枪械，调整数值和外观。点 **保存** 可将预设写到本机的 `枪械配置.json`。打开页面、浏览和保存预设都不会更改游戏文件。
4. **应用并开始游戏。** 点 **应用配置**，在弹窗中再次点 **应用配置**。完成后从 Steam 启动离线单人战役。开局武器在新游戏或第一关仓库起点发放，继续旧存档会沿用已有枪械。

**联机、更新游戏或更换模组前，请先还原。** 外观改动也会影响其他模式。退出游戏，点顶部的 **原版**，再点 **还原原版**。工具会保留你的自定义预设，不会读取或修改个人存档。

<a name="features"></a>

## 可以调整什么

| 页面 | 可调内容 |
| --- | --- |
| 11 种枪械 | 开局携带、无限备弹、免换弹、弹夹容量、伤害倍率、射速、穿透、击退、击杀回血、爆头慢动作。具体选项随枪械而异。 |
| 外观 | 自制皮肤以及部分皮肤配套的子弹和弹壳。单手枪与双枪共用外观，原版和部分机枪外观以型号标识代替预览图。 |
| 通用设置 | 开局手持、近战回血、慢动作速度、持续时长和触发间隔，还能查看最近的切换记录。 |
| 玩法 | 尸潮的敌人数量、速度、血量和同屏上限，以及连杀间隔和三档奖励。两种玩法默认关闭，可以单独或同时开启。 |

### 开局拿 MG42，挑战三倍尸潮

1. 在 **机枪** 页面打开 **开局携带**，到 **通用设置 → 开局手持** 选择 **机枪**。想使用 MG42 原本的造型，可在 **外观** 中选回 **原版外观**。
2. 进入 **玩法 → 尸潮模式**，点 **打开尸潮**。默认参数是敌人数量 3 倍、速度 1.2 倍、血量 1 倍，同屏上限 40。画面卡顿时可先降低敌人数量和同屏上限。
3. 在 **连杀奖励** 下点 **打开连杀**。默认需要在 3 秒内接上下一次击杀。达到 5 连杀后，射速提升至 1.5 倍，直到连杀中断。每 10 杀触发慢动作，每 20 杀触发身边爆炸。将某档门槛设为 0 可关闭该奖励。
4. 点 **应用配置** 并确认，然后从第一关仓库起点开始。

![玩法设置示例，敌人数量为 3 倍，同屏上限为 40，连杀奖励分别在 5、10 和 20 杀时触发](docs/screenshots/gameplay-zh-CN.png)

<a name="backup-and-compatibility"></a>

## 备份与兼容性

第一次应用时，工具会校验原版 `Assembly-CSharp.dll`，并在游戏目录中创建 `ggc2_Data\Managed\ggc2-player-stock.bak`。以后每次应用都从已验证的备份重新生成游戏程序。外观通过可逆的差异数据切换。请保留备份，避免同时使用多个修改工具。

本版本支持的原版 `Assembly-CSharp.dll` 应具有以下 SHA-256 值。这个值用于识别游戏文件，下载包的校验值请看对应的 `.zip.sha256` 文件。

```text
6BB6AFE1EFD15EF87E1692E38532DAF8B5C7F463DEB343E32CCFADEA2C228CCB
```

如果程序、资源或备份与支持的版本不匹配，工具会停止写入。使用过其他模组时，先用原工具还原。原版文件缺失时，先另存其他模组的备份，再到 Steam 的 **属性 → 已安装文件 → 验证游戏文件的完整性**。验证可能移除其他修改。如果验证后仍不兼容，请等待适配。

<a name="faq"></a>

## 常见问题

**为什么改了配置，进游戏却没变化？**

确认左下角的目录正确，退出游戏后点击 **应用配置** 并确认。只点 **保存** 会保留预设。开局枪械还需要从新游戏或第一关仓库起点领取。

**为什么不能调整弹夹？**

先关闭 **免换弹**。机枪和喷火器原版无需换弹，也可以手动为它们设置弹夹容量。

**如何让其他枪使用相同的数值？**

选好一把枪，点 **数值用到全部枪 → 复制数值**。各枪保留自己的外观，部分参数受枪械类型限制。检查后再点 **应用配置**。

**可以分享预设吗？**

可以。配置页只监听本机回环地址。配置、手动选择的游戏路径和切换记录保存在程序旁边。用 **导出便携包** 分享当前配置，包内不含语言偏好、游戏文件、本机游戏路径、存档或原版备份。

<a name="build-from-source"></a>

## 从源码构建

在 Windows x64 上安装 .NET 10 SDK 和 PowerShell 7，从仓库根目录运行以下命令。首次构建需要从 NuGet 还原 Mono.Cecil。构建玩家包、测试目录识别和语言切换都无需游戏文件。

```powershell
.\build-player.ps1
dotnet run --project .\验证\Tests.csproj -c Release -- finder
dotnet run --project .\验证\Tests.csproj -c Release -- language
```

[构建脚本](build-player.ps1) 会在 `dist` 中生成带默认配置的玩家版 ZIP 和 `.zip.sha256` 文件，并检查包内文件及可执行文件的哈希值。仓库已包含前端、外观差异数据、弹药资源和编译好的玩法模块。`finder` 检查游戏识别，`language` 检查语言记忆、双语提示和导出内容。

### 测试应用与还原

需要兼容的本地原版游戏。把第一行改为游戏目录。构建测试时会将原版程序集复制到测试输出目录。测试在临时游戏副本上验证备份、重复应用、玩法、导出、异常输入拒绝和还原，不启动游戏。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Guns, Gore and Cannoli 2'
$stock = Join-Path $game 'ggc2_Data\Managed\Assembly-CSharp.dll'
dotnet build .\验证\Tests.csproj -c Release "-p:StockAssembly=$stock"
dotnet .\验证\bin\Release\net10.0\GunsTests.dll player --game $game
```

### 重新编译玩法模块

仅在修改 [Modes.cs](Engine/玩法/Modes.cs) 后需要这一步。[模块构建脚本](Engine/玩法/build-modes.ps1) 使用 Windows 的 .NET Framework 3.5 编译器和游戏的 `Managed` 目录。请根据实际安装位置修改第一行。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Guns, Gore and Cannoli 2'
.\Engine\玩法\build-modes.ps1 -Managed (Join-Path $game 'ggc2_Data\Managed')
.\build-player.ps1
```

<a name="feedback-and-licensing"></a>

## 反馈与许可

遇到问题请在 [Issues](https://github.com/codexyd123/guns-config-center-player/issues) 提供工具版本、操作步骤和完整提示文字。请遮住本机路径，无需上传游戏、备份或存档。

- 原创代码和文档采用 [MIT 许可](LICENSE.txt)。
- 自制美术（含截图中展示的美术）、图标、皮肤差异数据 `looks.bin` 和弹药资源 `bullets.bin` 仅供本工具使用，不在 MIT 授权范围内。
- 第三方组件遵循[各自的许可](THIRD-PARTY-NOTICES.txt)。游戏和原版素材归各自权利人所有。

**简体中文** · [English](./README.en.md)
