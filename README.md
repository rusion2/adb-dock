<p align="center">
  <img src="src/AdbDock.App/Assets/AppIcon.svg" width="76" height="76" alt="ADB Dock 图标">
</p>

<h1 align="center">ADB Dock</h1>

<p align="center">把 Android 设备状态和常用操作，放到 Windows 桌面边缘。</p>

<p align="center"><strong>简体中文</strong> · <a href="README.en.md">English</a></p>

<p align="center">
  <a href="https://github.com/rusion2/adb-dock/releases/download/v0.2.0/AdbDock-0.2.0-win-x64-Setup.exe"><strong>下载 v0.2.0 正式版安装包（Windows x64）</strong></a><br>
  <a href="https://github.com/rusion2/adb-dock/releases/tag/v0.2.0">更新说明</a> · <a href="https://github.com/rusion2/adb-dock/releases/download/v0.2.0/AdbDock-0.2.0-win-x64-Setup.exe.sha256">SHA-256 校验文件</a>
</p>

<p align="center">连接设备需要 ADB，投屏才需要 scrcpy。两项工具均需单独获取。<br><a href="https://developer.android.com/tools/releases/platform-tools">官方 Android SDK Platform-Tools（含 ADB）</a> · <a href="https://github.com/Genymobile/scrcpy">官方 scrcpy</a></p>

<p align="center"><code>Windows x64</code> · <code>.NET 10</code> · <code>WPF</code></p>

<p align="center">
  <a href="#quick-start">快速开始</a> · <a href="#upgrade">升级旧版</a> · <a href="#preview">界面预览</a> · <a href="#usage">功能用法</a> · <a href="#development">源码构建</a> · <a href="#packaging">打包发布</a>
</p>

ADB Dock 是在 Windows 本地运行的 Android 设备助手。贴边浮窗、设备列表和各设备的操作面板可以同时显示。每台设备可以独立投屏、截图录屏、安装 APK、执行 ADB 命令或查看日志，无需账号或后端服务。

**v0.2.0 正式版** 可以同时打开多台设备的操作面板。例如在一台手机上录屏时，可以在另一台上执行 ADB 命令、查看日志。浮窗始终可用，点击车厢、虫节或其他设备格即可切换操作对象。

- [七套浮窗主题](#preview)支持鼠标跟随，设备列表、操作面板和贴边色条同步换肤。
- [截图与录屏](#recording)支持单设备保存 PNG 或录制最长 3 分钟的无声 MP4。
- [ADB 命令](#commands)提供 10 类共 200 条预设，支持搜索、按最近使用排序和自定义命令导入导出。

从 v0.1.3 或测试版升级时，请先等录屏和文件传输完成，再按[升级步骤](#upgrade)运行安装包。[版本约定](docs/versioning.md)

## 主要功能

- **设备状态一眼可见**：区分在线、未授权、离线、无设备和 ADB 异常，统计在线数与发现总数。
- **浮窗常驻**。可停靠在屏幕四边。设备列表、各台设备的操作面板均可独立开关。
- **六项常用操作**：scrcpy 投屏、PNG 截图与 MP4 录屏、APK 安装、ADB 命令、设备信息和 Logcat。操作始终绑定所选序列号。
- **正则日志筛选**：缓存最近最多 20,000 行，支持筛选、清除、暂停显示、复制和导出。
- **整机性能监控**：在设备信息中查看 CPU、内存、电量和电池温度，支持手动开始、暂停与断连停止。
- **当前用户安装**：安装版自带 .NET 运行时，支持登录启动与卸载；不需要管理员权限。

<a id="preview"></a>
## 界面预览

以下为原生 WPF 界面，设备、日志和指标均来自测试数据。应用界面目前为中文；本仓库提供中英文文档。

<p align="center">
  <img src="docs/images/device-panel.png" width="320" alt="设备面板：在线数量、设备列表与状态">
  <img src="docs/images/device-actions.png" width="320" alt="独立设备面板的序列号和六项操作">
</p>

<p align="center">
  <img src="docs/images/logcat.png" width="320" alt="Logcat 日志正则筛选">
  <img src="docs/images/performance.png" width="320" alt="设备信息与整机性能监控">
</p>

<p align="center">
  <img src="docs/images/first-launch.png" width="300" alt="连接 Android 设备的引导">
  <img src="docs/images/dock-themes.png" width="363" alt="浮窗主题和独立设备面板设置">
</p>

<p align="center">
  <img src="docs/images/docked-bar.png" width="213" alt="设备尾号和连接状态">
  <img src="docs/images/dock-train.png" width="263" alt="蒸汽小火车主题，每节车厢对应一台设备">
  <img src="docs/images/dock-caterpillar.png" width="263" alt="毛毛虫主题，每节身体对应一台设备">
</p>

<a id="quick-start"></a>
## 快速开始

可在 [GitHub Releases](https://github.com/rusion2/adb-dock/releases) 查看是否有适用的安装包。也可以直接[从源码运行](#development)，或用[打包脚本](#packaging)在本地生成安装包或便携包。

- **安装版**：运行生成的 `*win-x64-Setup*.exe`。默认安装到 `%LOCALAPPDATA%\Programs\AdbDock`，自带 .NET 10 运行时，提供开始菜单和卸载入口，桌面快捷方式可选。
- **便携版**：完整解压 ZIP 后运行 `AdbDock.exe`。默认便携版需要 **Windows x64 .NET 10 Desktop Runtime**；`self-contained` 版本已包含运行时。

下载后可在 PowerShell 中运行 `Get-FileHash .\AdbDock-0.2.0-win-x64-Setup.exe -Algorithm SHA256`，将结果与上方校验文件中的哈希值对照。

首次安装时默认勾选“登录 Windows 后自动启动”，可在安装向导或应用设置中关闭。

<a id="upgrade"></a>
### 升级已安装的版本

1. 旧版可以继续运行，或留在系统托盘。打开新版 `*win-x64-Setup*.exe`，在向导中点击 **安装**。
2. 安装器会请求旧版正常退出，等它保存设置并关闭后再替换文件。如果旧版没有响应，安装器会在覆盖文件前停下。此时请完成当前操作，在托盘菜单选择 **退出 ADB Dock**，然后回到向导点击 **重试**。
3. 安装完成后启动 ADB Dock，在**设置**底部确认版本号。已有配置和截图会保留，此前关闭的登录自启动也会保持关闭。

### 配置 ADB 与 scrcpy

1. 完整解压 Windows 版 Android SDK Platform-Tools。如需投屏，再完整解压 Windows 版 scrcpy。
2. 打开右上角的 **设置**，在 **ADB 路径**中选择解压目录里的 `adb.exe`。如需投屏，在 **scrcpy 路径**中选择 `scrcpy.exe`。也可将工具目录加入 `PATH`，并将对应设置留空。
3. 点击 **检测工具**，分别查看 ADB 和 scrcpy 的检测结果。ADB 可用时即可连接设备，scrcpy 可以留空。点击 **保存** 应用路径并刷新设备列表。

工具依次从 **设置中的指定路径 → 系统 PATH → 程序目录 `tools/`** 查找。指定路径无效时，请在设置中更正或清空。

<details>
<summary>将工具放在程序目录中</summary>

```text
AdbDock.exe
AdbDock.dll
...其他发布文件
tools/
  platform-tools/
    adb.exe
    ...官方发行目录中的 DLL、依赖与许可文件
  scrcpy/
    scrcpy.exe
    ...服务端、DLL、依赖与许可文件
```

保留工具的完整发行文件，不要只复制可执行文件。

</details>

### 连接设备

1. 解锁 Android 设备，在 **开发者选项**中开启 **USB 调试**。
2. 用支持数据传输的 USB 线连接电脑。手机弹出 **允许 USB 调试吗？** 时，确认是当前电脑后点击 **允许**。
3. 设备列表会自动刷新。设备显示 **在线** 后，点击该设备进入操作页。若显示 **未授权**，请在手机上确认授权；若显示 **离线**，可点击设备查看连接指引。

通过 ADB 建立的网络连接也会显示在设备列表中。安装 APK 和执行命令会作用于所选设备，执行前请确认页面中的序列号。

<a id="usage"></a>
## 功能用法

### 桌面交互

| 想做什么 | 操作 |
| --- | --- |
| 查看全部设备 | 点击浮窗末端的小球、车头或角色，再点击一台在线设备进入操作面板。 |
| 直接操作一台设备 | 点击浮窗上的设备色块，或从色块向左滑动，直接打开所选设备的操作面板。点击离线或未授权设备会显示连接指引。 |
| 同时操作多台设备 | 依次点击浮窗或列表里的不同设备。每个面板固定绑定一台设备，色块右上角的小圆点表示面板已打开。再次点击会把对应面板带到前面。 |
| 区分同名设备 | 在操作面板点击 **备注**，也可在设备列表右键编辑。浮窗可显示序列号末两位或手机图标，绿、橙黄、灰分别表示在线、未授权和离线。悬停查看备注及完整序列号。 |
| 快捷截图 | 点击设备列表中的相机按钮，直接将 PNG 保存到设置中的截图目录。底栏的 **打开图片** 会打开最近一张。在 **截图 / 录屏** 中选择 **截图另存为** 可以指定位置和文件名。 |
| 移动浮窗 | 按住浮窗另一端的短条或尾部装饰拖动，达到 Windows 的拖动阈值后浮窗就会移动。原地松手保持收起，使用键盘时可聚焦该区域，用方向键切换停靠边。 |
| 关闭面板或退出 | 操作面板上的 **×** 只关闭当前面板。列表的 **×** 只隐藏列表。可用浮窗或托盘重新打开列表。在托盘选择 **退出 ADB Dock** 结束程序。 |

**设置 → 贴边浮窗 → 浮窗主题** 中有七套可跟随鼠标的预览。选中后点击 **保存**，贴边条、收起色条、设备列表和所有已打开的设备面板会一起切换。重启后保留选择，切换主题时面板位置和运行中的任务保持不变。

| 主题 | 每台设备 | 跟随鼠标的部分 |
| --- | --- | --- |
| 蒸汽小火车 | 车厢 | 车头冒出的烟 |
| 毛毛虫 | 一节身体 | 毛毛虫的眼睛 |
| 深海潜艇 | 舷窗 | 探照灯 |
| 星际列车 | 太空舱 | 雷达 |
| 像素机仔、紫葡萄、蜜桃团子 | 不同造型的色块 | 面罩、瞳孔或表情 |

[查看七套主题的设置预览](docs/images/dock-themes.png)

**设置 → 贴边浮窗** 可独立选择设备显示方式和是否缩为色条。默认显示序列号末两位。鼠标离开浮窗 1 秒后，浮窗缩成 10 DIP 宽的分段色条，移入即可恢复 30 DIP 浮窗。关闭 **贴边后缩为色条** 可始终保留设备块。

**设置 → 独立设备面板** 可配置默认置顶、自动收起、记忆位置、新窗口自动错开和断开后保留面板。每台设备右上角的时钟和图钉分别控制自动收起与置顶，单独设置优先。设备断开时，面板默认保留，重新连接后可继续操作，不会重放中断的任务。

**设备列表** 在首次发现在线设备后默认自动收起，独立设备面板默认保持打开。等待时间可设为 1–300 秒，默认 2 秒。开启 **显示浮窗** 时，将设备列表标题栏拖向工作区边缘可调整浮窗位置并收起列表。

每个设备面板分别保留本次运行最近 20 条结果和最近一次截图或录屏。列表底部的 **结果** 汇总所有设备的最近 20 条记录。关闭设备面板后，已打开的命令、日志、设备信息窗口和后台任务继续运行。

<a id="recording"></a>
### 录屏

选择在线设备，点击 **截图 / 录屏 → 开始录屏**。原按钮显示计时，点击 **停止** 保存无声 MP4，最长 3 分钟。关闭面板不会停止录制，重新点击浮窗上的同一台设备即可停止。文件保存在设置中的 **截图和录屏默认目录**，点击底栏 **打开视频** 查看。

录制使用 [Android screenrecord](https://developer.android.com/tools/adb#screenrecord)，无需安装额外编码器。设备需有可用存储空间。请在断开设备或退出前停止录屏并等待保存完成。下载失败时查看 **结果** 中的设备临时路径。

<a id="commands"></a>
### ADB 命令

内置 **200 条常用命令，分为 10 类**。先选分类，或直接搜索中文名称、命令片段，例如 `pm path`、`gfxinfo`、`崩溃`。每次执行成功后，命令移到所属列表顶部，重启后保留顺序。常用和自定义分别排序，预览、取消和失败都不会改变顺序。

**指定应用** 中的 21 条命令共用一个包名输入框。填入包名后，可连续查 APK 路径、启动入口、应用版本、内存、逐帧耗时和退出原因。命令预览会同步更新。关闭窗口后清空包名，点击 **保存为自定义** 可保留填好包名的命令。

![按包名查询 APK 安装路径（模拟设备）](docs/images/app-commands.png)

命令参考 [ADB](https://developer.android.com/tools/adb)、[dumpsys](https://developer.android.com/tools/dumpsys)、[Logcat](https://developer.android.com/tools/logcat)、[系统设置](https://developer.android.com/reference/android/provider/Settings) 和 [AOSP 包管理器](https://android.googlesource.com/platform/frameworks/base/+/main/services/core/java/com/android/server/pm/PackageManagerShellCommand.java)。部分设置页和诊断选项取决于 Android 版本、设备厂商与系统权限。

选择常用命令可预览内容，点击 **执行命令** 查看输出和退出码。例如 **打开系统设置** 会在当前 Android 设备上打开设置首页。点击 **新建** 填写名称和命令，或修改常用命令后点 **保存为自定义**。选中已有自定义命令可修改或删除。自定义命令执行前需确认设备和内容，超时为 120 秒。取消操作会停止当前 ADB 客户端，已经生效的更改不会撤销。

- 可以省略 `adb` 前缀。程序自动绑定所选设备，请勿添加 `-s`、`-t` 或全局选项。支持 `shell`、`exec-out`、`get-state`、`get-serialno`、`get-devpath`、`logcat`、`install`、`uninstall`、`push`、`pull`、`forward` 和 `reverse`。本机文件建议使用绝对路径，含空格时加引号。
- **导出** 仅包含自定义命令。**导入** 校验整份 JSON，遇到同名命令保留本地版本，不自动执行。文件上限 1 MiB，最多 200 条。命令以明文保存在 `%LOCALAPPDATA%\AdbDock\commands.json`，分享前请检查是否含敏感参数。

```json
[
  { "name": "屏幕大小", "command": "adb shell wm size" },
  { "name": "系统语言", "command": "shell getprop persist.sys.locale" }
]
```

### 日志筛选

在“查看日志”的正则输入框中填写表达式，例如：

```regex
error|fatal
```

默认区分大小写。使用 `(?i)error|fatal` 可忽略大小写；清除表达式可恢复当前缓存中的全部日志。无效表达式保留上一次有效筛选，耗时过长的表达式会暂停筛选并提示修改。

缓存最多保留 **20,000 行**，同时限制为约 **32 MiB 原始文本**，单行最多 8,000 字符。复制和导出以当前显示内容为准。**暂停显示**会保留阅读位置，后台继续缓存新日志并统计新增行数。点击 **回到最新** 可查看缓存中保留的匹配内容。

### 性能监控

进入“设备信息”，点击“开始监控”读取整机 CPU 占用、已用 / 总内存、电量和**电池温度**。CPU 需要两个有效样本；每次采样完成后等待约 2 秒再刷新。部分指标无法读取时会显示原因，其他指标继续更新。

暂停、关闭窗口或设备断开会停止采样，重连后需手动开始。该窗口的复制与导出仅包含静态设备信息。

### 配置与卸载

配置和本地错误日志默认位于 `%LOCALAPPDATA%\AdbDock`。便携版与源码运行不会自行注册登录启动；安装版以安装向导和设置中的选择为准。登录启动不包含崩溃后自动拉起。

卸载前，在托盘菜单选择 **退出 ADB Dock**，再从 Windows“已安装的应用”或开始菜单卸载。卸载移除本程序随附的文件、快捷方式和对应启动项，保留用户配置、日志、截图及安装目录中后来加入的无关文件。退出只结束本程序的客户端会话，不停止共享 ADB server。

<a id="development"></a>
## 从源码构建

需要 **Windows x64、Git 和 .NET 10 SDK**。在 PowerShell 中执行：

```powershell
git clone https://github.com/rusion2/adb-dock.git
cd adb-dock
dotnet build .\AdbDock.sln -c Release --disable-build-servers -m:1 -nr:false
.\src\AdbDock.App\bin\Release\net10.0-windows\AdbDock.exe
```

### 自动检查

完成构建后，运行无需第三方测试框架的核心检查：

```powershell
.\tests\AdbDock.Checks\bin\Release\net10.0\AdbDock.Checks.exe
```

<details>
<summary>原生界面、自启动与安装流程检查</summary>

UI 检查需要可交互的 Windows 桌面，使用独立实例标识、假设备和独立配置，可与已安装客户端并行运行，不向真实手机安装应用或发送按键。发布程序启动与单实例检查仍使用正式入口，运行该项前需从托盘退出已有客户端。

```powershell
$fixture = (Resolve-Path '.\tests\AdbDock.Checks\bin\Release\net10.0\AdbDock.Checks.exe').Path
$uiChecks = (Resolve-Path '.\tests\AdbDock.UiChecks\bin\Release\net10.0-windows\AdbDock.UiChecks.exe').Path
& $uiChecks $fixture (Join-Path $PWD 'artifacts\ui-checks')
& $uiChecks --startup-checks (Join-Path $PWD 'artifacts\startup-checks')
```

自启动专项使用临时注册表测试键，不修改实际启动项。安装、升级和卸载检查使用独立安装目录、快捷方式和测试注册表：

```powershell
.\scripts\TestInstaller.ps1 `
  -PayloadDirectory 'C:\path\to\self-contained-output' `
  -NsisCompilerPath 'C:\path\to\makensis.exe'
```

</details>

核心和原生界面检查覆盖首次连接、ADB 发现异常恢复、同一序列号重连、截图校验、日志暂停和浮窗停靠。安装流程、真机和多屏 DPI 的验收范围见[开发进度](docs/development.md)。

<a id="packaging"></a>
## 打包发布

```powershell
# 自包含 Windows x64 安装程序：构建、核心检查、发布、NSIS 打包
.\scripts\BuildInstaller.ps1

# 需要 Desktop Runtime 的便携 ZIP
.\scripts\Publish.ps1

# 自带运行时的便携 ZIP
.\scripts\Publish.ps1 -SelfContained
```

输出写入 `artifacts\`，包含安装程序或 ZIP、SHA256 校验文件及验证信息 JSON。每次使用新目录，保留已有产物。安装包默认支持当前用户登录启动，仍需单独配置 ADB / scrcpy。

首次打包需要联网还原运行时包；安装器脚本会下载并校验固定版本的 NSIS 3.13 便携编译器，不向系统安装 NSIS。安装器构建的运行时包缓存位于 `.build\nuget-packages`。

<details>
<summary>高级打包选项</summary>

- 两个脚本均支持 `-IncludeUiChecks`，额外执行原生窗口和发布启动检查；需要可交互桌面并退出其他客户端。
- `-SkipChecks` 跳过核心检查，仅在已单独完成验证后使用；跳过状态会写入 JSON，不能与 `-IncludeUiChecks` 同用。
- 安装器支持 `-NsisCompilerPath` 指定已有 NSIS 3.13 编译器，以及 `-PayloadDirectory` 复用完整自包含发布目录。
- 自包含目录必须保留全部运行时文件；脚本会补入项目说明、.NET 许可和第三方声明，并生成精确卸载清单。

</details>

## 常见问题

- **ADB 不可用**：确认已完整解压 Windows 版 Platform-Tools，再在设置中检测并保存路径。
- **设备未授权或离线**：解锁手机确认 USB 调试授权，并检查 USB 线是否支持数据传输。应用会自动刷新状态。
- **投屏无法启动**：检查 scrcpy 完整发行目录及路径；投屏失败不会改变 ADB 在线数量。
- **便携程序不能启动**：确认安装的是 .NET 10 **Desktop Runtime**，或使用自包含版本。
- **受限环境构建失败**：可在当前 PowerShell 会话设置 `$env:MSBuildEnableWorkloadResolver = 'false'`；需要隔离 CLI 配置时，再设置 `$env:DOTNET_CLI_HOME = Join-Path $PWD '.build\dotnet-home'`。

## 项目结构与更多说明

```text
src/AdbDock.App/        WPF 窗口、托盘、设置、日志与性能界面
src/AdbDock.Core/       ADB 通信、任务取消、进程与投屏会话
tests/                 核心检查与原生窗口检查
installer/             NSIS 安装与卸载脚本
scripts/               打包、安装验证与图标生成
docs/                  需求、验收、版本约定与原生界面截图
index.html             浏览器交互原型，仅使用模拟设备与命令
```

[需求与验收基线](docs/requirements.md) · [开发进度与待验收项目](docs/development.md) · [版本约定](docs/versioning.md) · [反馈问题](https://github.com/rusion2/adb-dock/issues)
