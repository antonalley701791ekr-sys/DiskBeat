# DiskBeat

🌐 **简体中文** | [English](README.en.md)

让 Windows「此电脑」里的磁盘容量条跟着音乐跳动。DiskBeat 分析扬声器或耳机正在播放的声音，把低音、人声和高频分别映射到不同磁盘上。

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/diskbeat.png">
  <img src="docs/diskbeat.gif" alt="音乐频谱模式演示：四块示例磁盘的容量条分别随鼓点、低音、人声和高音起伏，可用空间数字同步变化。">
</picture>

*音乐频谱模式演示，使用模拟信号和示例磁盘。*

**它只改变显示，不改变磁盘的实际容量。** 想查看真实剩余空间时，按 `Ctrl + Alt + F9` 即可暂停并恢复原样。

[下载最新版](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/latest) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [更新记录](CHANGELOG.md) · [MIT 许可](LICENSE)

## 系统要求

DiskBeat 需要 Windows 自带的文件资源管理器，且「此电脑」使用 **平铺** 视图。以下是 **v1.2.0** 的兼容性说明：

| 系统版本 | 下载哪个包 | 验证情况 |
| --- | --- | --- |
| Windows 10 22H2（64 位，内部版本 19045） | `win-x64` | 在此系统上，64 位和 32 位进程均通过了全部 12,121 项自动化检查。 |
| Windows 10 22H2（32 位） | `win-x86` | 提供 32 位构建，尚未在 32 位 Windows 上单独实测。 |
| Windows 11（x64，如 24H2、25H2） | `win-x64` | .NET 10 支持这些系统版本，尚未在这些版本上验证资源管理器中的显示效果。 |

不确定系统版本？打开 **设置 → 系统 → 关于**，查看「系统类型」和「Windows 规格」中的版本号。

不提供原生 ARM64 版本。更早的 Windows 10 版本未经验证，Windows 7、8、8.1、macOS 和 Linux 不受支持。可参阅微软的 [.NET 10 系统支持列表](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)；运行时支持不代表 DiskBeat 已在该系统上实测。

## 下载与运行

| Windows 架构 | 免安装版（解压后运行 `DiskBeat.exe`） | MSI 安装版（当前用户，含开始菜单快捷方式） |
| --- | --- | --- |
| x64（多数电脑） | [下载 ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x64-portable.zip) | [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x64.msi) · [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x64-en-US.msi) |
| x86（32 位） | [下载 ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x86-portable.zip) | [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x86.msi) · [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/DiskBeat-1.2.0-win-x86-en-US.msi) |

**v1.2.0** 的所有包均自带运行时，任选一个即可。升级前请先在托盘中退出旧版。可用 PowerShell 的 `Get-FileHash .\文件名 -Algorithm SHA256` 与 [SHA256SUMS.txt](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.2.0/SHA256SUMS.txt) 核对下载文件。

**选择安装位置**：在 MSI 向导的「目标文件夹」页输入完整路径，或点「更改」选择当前用户可写的专用目录，如 `D:\Apps\DiskBeat`。默认位置是 `%LOCALAPPDATA%\DiskBeat`。完成页会显示最终路径，可直接启动 DiskBeat，以后也能从开始菜单打开。

**升级时换目录**：向导会预填旧位置。如果已开启「登录 Windows 时启动」，请先在旧版中关闭，换目录装好后再开启。更换目录或卸载都不会删除个人设置。

1. 启动 DiskBeat，打开文件资源管理器中的「此电脑」，将视图切换到 **平铺**。
2. 播放一首歌。默认的「音乐频谱」模式会让不同磁盘响应不同频段。
3. 双击系统托盘里的 DiskBeat 图标打开设置。只有一块磁盘？可以添加几块虚拟磁盘，让它们分别响应鼓点、人声和高音。虚拟磁盘只用于显示，不会挂载新卷。

## 磁盘乐队

在 **设置 → 外观 → 磁盘主题** 选择「磁盘乐队」。播放音乐时可以在设置里同时预览底鼓、贝斯、人声、镲片、钢琴和电吉他。这个主题可搭配全部 10 种律动模式，默认仍使用 Windows 原生外观。

不用播放音乐也能试。点六件乐器下方的 **「无声试演 · 8 秒」**，先看底鼓敲下、贝斯持续振动，再看镲片加入。测试只在内存中运行，可以随时停止。

![磁盘乐队的六种乐器图标和容量条](docs/diskband.png)

**音乐停止，乐队仍在。**「音乐停止后保留乐队外观」默认开启。静音时，乐器图标、名称和容量条纹理保留，动画停下。真实盘显示实际容量，虚拟盘显示设定值。取消勾选后，静音超时会恢复原样。

「显示乐器名」可独立开关。标题如「底鼓 (C:)」或「贝斯 · 工作资料 (D:)」会保留盘符和自定义卷标，不会修改真实卷标。关闭乐器名、容量条和数字动画，就只替换图标。

[查看磁盘乐队设计方案：乐器造型、声音特征、动画参数与可选别名](docs/diskband.md)

- 在「外观 → 分配乐器」为真实盘和虚拟盘分别选择乐器。选择「自动」时，默认按上述顺序循环分配。只有一块磁盘时，可在「磁盘」页添加虚拟盘。
- 在「磁盘」页保留「频段角色 → 自动分配」，让乐器响应频谱、起音和延音特征。手动指定频段、声道或特殊角色时，保留原有信号，乐器只改变外观。这是实时特征估算，不是音源分离，多件乐器可能同时响应。
- 暂停 DiskBeat 或切回 Windows 主题仍可恢复原样，不会清除乐器选择。

## 试试这些模式

- **左右声道**：相邻磁盘交替显示左、右声道，适合观察立体声的变化。
- **波浪**：让鼓点沿盘符顺序传播，可调整方向与延迟。
- **空间守恒**：让各盘之间的可用空间数字此消彼长，同时保持参与磁盘的可用空间总和不变。

共提供 10 种模式。可以为每块盘单独指定频段，调整灵敏度、低频增益和静音恢复时间，也可以让模式定时轮换。

## 控制与排查

| 默认快捷键 | 操作 |
| --- | --- |
| `Ctrl + Alt + F7` | 暂停或继续，可在设置中更换功能键 |
| `Ctrl + Alt + F8` | 显示或隐藏定位框 |
| `Ctrl + Alt + F9` | 恢复真实容量显示并暂停 |
| `Ctrl + Alt + F10` | 完全退出。仅关闭设置窗口会继续在托盘运行 |

- **MSI 一闪而过**：先在开始菜单搜索 DiskBeat。若未安装，查看安装失败页上的日志路径。若连向导都没出现，在安装包所在目录打开命令提示符（cmd），运行 `msiexec /i "DiskBeat-1.2.0-win-x64.msi" /L*V "%TEMP%\DiskBeat-install.log"`（替换为实际文件名）。分享报错时请遮挡用户名和个人路径。
- **有声音但没有律动**：确认「此电脑」处于平铺视图，检查设置中的播放设备是否与播放器一致。切换耳机后可以点「重新连接」。
- **网盘或光驱不见了**：默认会遮住部分非磁盘设备，并将磁盘排到前面。可在设置中关闭这项功能，也可以关闭自动切换平铺视图。
- **容量条对不齐**：打开「调试与校准」，先用定位框检查位置，再手动校准。调整窗口大小或显示缩放后，等资源管理器完成布局再校准。

## 数据与隐私

DiskBeat 通过 WASAPI 回环分析播放输出，不使用麦克风。音频在内存中处理，不保存录音。设置和校准信息保存在 `%LOCALAPPDATA%\DiskBeat\settings.json`，无需上传；报告问题时请遮挡截图中的盘符名称、个人路径和设备信息。

## 从源码构建

在 Windows 上安装 .NET 10 SDK，在仓库根目录运行：

```powershell
dotnet build .\DiskBeat.sln -c Release
dotnet run --project .\tests\DiskBeat.Tests -c Release --no-build
dotnet run --project .\src\DiskBeat -c Release --no-build -- --settings
```

生成单文件免安装程序或 MSI：

```powershell
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX64
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX86
.\installer\build.ps1
```

产物位于 `publish/`。安装包脚本首次运行时会在项目内安装 WiX 和 UI 扩展，默认生成简体中文向导；用 `.\installer\build.ps1 -Culture en-US` 生成英文向导。`tools/ExplorerInspector` 是本地布局诊断工具，普通用户无需运行。

## 许可

DiskBeat 源码采用 [MIT 许可证](LICENSE)。随发行包提供的 .NET、NAudio 等第三方组件适用各自的[许可与声明](licenses/)。历史版本的改动、已知限制和源码留存情况见 [CHANGELOG.md](CHANGELOG.md)。
