# DiskBeat

**简体中文** · [English](README.en.md) · [在线试演](https://antonalley701791ekr-sys.github.io/DiskBeat/?lang=zh) · [下载 Windows 版](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/latest) · [更新记录](CHANGELOG.md) · [MIT 许可](LICENSE)

**让 Windows「此电脑」里的磁盘容量条跟着音乐跳动。** C 盘敲鼓，D 盘弹贝斯，其他盘也能加入。只有一块磁盘？加几块虚拟盘就能凑齐一支乐队。

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/diskband.png">
  <img src="docs/diskband.gif" alt="六块示例磁盘响应模拟信号，鼓面弹起、贝斯琴弦振动、钢琴琴键依次亮起。">
</picture>

**[在线听 8 秒，看六块磁盘怎么跳 →](https://antonalley701791ekr-sys.github.io/DiskBeat/?lang=zh)** 打开时无声，点「试听 8 秒」就能听到浏览器在本机生成的节拍，不用安装或准备歌曲。也可以点「选择音频」播放自己的歌，切换「磁盘乐队」和[默认的 Windows 外观](#windows-原生外观)。网页只用示例磁盘近似展示频谱，不上传文件，不读取真实磁盘。

**不改文件、卷标或实际容量。** 按 `Ctrl + Alt + F9` 即可暂停并查看真实容量。声音只在本机分析，不用麦克风，不保存录音。

## 下载与运行

| Windows 架构 | 免安装版（解压后运行 `DiskBeat.exe`） | MSI 安装版（选择向导语言） |
| --- | --- | --- |
| x64（多数电脑） | [下载 ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64-portable.zip) | [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64.msi) · [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x64-en-US.msi) |
| x86（32 位） | [下载 ZIP](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86-portable.zip) | [简体中文](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86.msi) · [English](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/DiskBeat-1.4.0-win-x86-en-US.msi) |

多数电脑选 **x64 免安装版**，解压后运行 `DiskBeat.exe`。所有包均自带运行时。升级前请先从托盘退出旧版。

1. 首次启动会打开「快速上手」。点 **「无声试演 · 8 秒」**，不放音乐、不开资源管理器也能看全六件乐器。
2. 想要上图的效果？把 **磁盘主题** 切换到 **磁盘乐队**。喜欢原来的磁盘图标就保留「Windows 原生」。
3. 点 **打开此电脑**，选择 **查看 → 平铺**，然后播放音乐。双击系统托盘图标可以重新打开设置。

新配置默认保留资源管理器的视图和设备顺序。「常规」里的自动切换平铺、隐藏其他设备均可自行开启。升级会保留已保存的选择。

<details>
<summary>从 ZIP 换到 MSI、升级、卸载与 SHA-256 校验</summary>

- **安装位置和语言**：MSI 仅为当前用户安装，默认目录是 `%LOCALAPPDATA%\DiskBeat`。可在「目标文件夹」页输入完整路径（如 `D:\Apps\DiskBeat`），或点「更改」选择可写的专用目录。下载表里的语言只决定安装向导的语言。应用首次默认跟随系统，可在 **常规 → 界面语言** 切换。
- **从 ZIP 换到 MSI**：两者共用 `%LOCALAPPDATA%\DiskBeat\settings.json`，不用复制配置。但启动项指向原来的程序。若已开启 **常规 → 登录 Windows 时启动**，先在原副本中关闭，再右键托盘图标选择 **退出 DiskBeat**。请将 MSI 安装到与 ZIP 解压位置不同的目录，从开始菜单打开新副本后再开启。
- **换目录后提示启动项冲突？** 仅关闭设置窗口不会退出程序。请从托盘退出新副本，打开原副本，确认上述选项已勾选后取消勾选。再从托盘退出，打开新副本并开启。若已移走免安装版，可先把可信的原副本放回原目录。不要运行或删除不认识的启动项。
- **升级或卸载 MSI**：升级向导会预填原目录。卸载前请关闭「登录 Windows 时启动」，再从 Windows 的「应用」设置卸载。个人配置会保留。

可用 PowerShell 的 `Get-FileHash .\文件名 -Algorithm SHA256` 与 [SHA256SUMS.txt](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/download/v1.4.0/SHA256SUMS.txt) 核对下载文件。

</details>

## 磁盘乐队

在 **设置 → 外观 → 磁盘主题** 选择「磁盘乐队」。播放音乐时可以在设置里同时预览底鼓、贝斯、人声、镲片、钢琴和电吉他。这个主题可搭配全部 10 种律动模式，默认仍使用 Windows 原生外观。

「快速上手」里的试演只在本页展示。要让「此电脑」里的磁盘也参与试演，请启用「磁盘乐队」后，在「外观」页点 **「无声试演 · 8 秒」**。先看底鼓敲下、贝斯持续振动，再看镲片加入。可以随时停止。

**音乐停止，乐队仍在。**「音乐停止后保留乐队外观」默认开启。静音时，乐器图标、名称和容量条纹理保留，动画停下。真实盘显示实际容量，虚拟盘显示设定值。取消勾选后，静音超时会恢复原样。

「显示乐器名」可独立开关。标题如「底鼓 (C:)」或「贝斯 · 工作资料 (D:)」会保留盘符和自定义卷标，不会修改真实卷标。关闭乐器名、容量条和数字动画，就只替换图标。

[查看磁盘乐队设计方案：乐器造型、声音特征、动画参数与可选别名](docs/diskband.md)

- 在「外观 → 分配乐器」为真实盘和虚拟盘分别选择乐器。选择「自动」时，默认按上述顺序循环分配。只有一块磁盘时，可在「磁盘」页添加虚拟盘。虚拟盘只用于显示，不会挂载新卷。
- 在「磁盘」页保留「频段角色 → 自动分配」，让乐器响应频谱、起音和延音特征。手动指定频段、声道或特殊角色时，保留原有信号，乐器只改变外观。这是实时特征估算，不是音源分离，多件乐器可能同时响应。
- 暂停 DiskBeat 或切回 Windows 主题仍可恢复原样，不会清除乐器选择。

## Windows 原生外观

喜欢原来的磁盘图标？保留默认的「Windows」主题和「音乐频谱」模式，只让容量条和可用空间数字跟着音乐变化。

<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/diskbeat.png">
  <img src="docs/diskbeat.gif" alt="音乐频谱模式演示：四块示例磁盘的容量条分别随鼓点、低音、人声和高音起伏，可用空间数字同步变化。">
</picture>

*音乐频谱模式演示，使用模拟信号和示例磁盘。*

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

- **MSI 一闪而过**：先在开始菜单搜索 DiskBeat。若未安装，查看安装失败页上的日志路径。若连向导都没出现，在安装包所在目录打开命令提示符（cmd），运行 `msiexec /i "DiskBeat-1.4.0-win-x64.msi" /L*V "%TEMP%\DiskBeat-install.log"`（替换为实际文件名）。分享报错时请遮挡用户名和个人路径。
- **有声音但没有律动**：点 **快速上手 → 没有律动？**，或直接打开 **调试与校准**。对照「音频」「此电脑」「律动」三行提示操作。如果声音低于噪声门，去「音频」调低噪声门；如果没有信号，核对播放设备。切换耳机后可点「重新连接」。
- **配置暂时只读**：启动时如果配置文件被占用或无法读取，本次调整只在内存中生效，不会用默认值覆盖原文件。请解除占用或检查权限，从托盘退出后重新启动。
- **网盘或光驱不见了**：如果从旧版升级，请到「常规」取消勾选「隐藏网盘、光驱等设备，将磁盘排到最前面」。
- **容量条对不齐**：打开「调试与校准」，先用定位框检查位置，再手动校准。调整窗口大小或显示缩放后，等资源管理器完成布局再校准。

仍有问题？复现时点 **调试与校准 → 预览反馈摘要**。核对后可点 **复制摘要**，自行粘贴到[问题反馈](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new?template=bug.yml)里。摘要不含盘符、卷标、容量、设备名或个人路径，不会自动发送。预览时的内容会保持不变，需要更新时点「刷新摘要」。

## 数据与隐私

DiskBeat 通过 WASAPI 回环分析播放输出，不使用麦克风。音频在内存中处理，不保存录音。设置和校准信息保存在 `%LOCALAPPDATA%\DiskBeat\settings.json`，无需上传；报告问题时请遮挡截图中的盘符名称、个人路径和设备信息。

## 系统要求

DiskBeat 需要 Windows 自带的文件资源管理器，且「此电脑」使用 **平铺** 视图。以下是 **v1.4.0** 的兼容性说明：

| 系统版本 | 下载哪个包 | 验证情况 |
| --- | --- | --- |
| Windows 10 22H2（64 位，内部版本 19045） | `win-x64` | 在此系统上，64 位和 32 位进程均通过了全部 12,200 项自动化检查。 |
| Windows 10 22H2（32 位） | `win-x86` | 提供 32 位构建，尚未在 32 位 Windows 上单独实测。 |
| Windows 11（x64，如 24H2、25H2） | `win-x64` | .NET 10 支持这些系统版本，尚未在这些版本上验证资源管理器中的显示效果。 |

不确定系统版本？打开 **设置 → 系统 → 关于**，查看「系统类型」和「Windows 规格」中的版本号。

不提供原生 ARM64 版本。更早的 Windows 10 版本未经验证，Windows 7、8、8.1、macOS 和 Linux 不受支持。可参阅微软的 [.NET 10 系统支持列表](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)；运行时支持不代表 DiskBeat 已在该系统上实测。

## 参与项目

[报告问题或提出建议](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new/choose) · [贡献指南与 Windows 实测清单](CONTRIBUTING.md)

## 从源码构建

[![Windows CI](https://github.com/antonalley701791ekr-sys/DiskBeat/actions/workflows/windows.yml/badge.svg)](https://github.com/antonalley701791ekr-sys/DiskBeat/actions/workflows/windows.yml)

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

要生成全套发行包，请在干净的 Git 工作区用 PowerShell 7 运行 `pwsh -File .\installer\package.ps1`。脚本核对程序内的提交号、架构、包内文件和两份 README 的下载链接后，将 6 个包和 SHA-256 校验文件写入 `publish/<版本号>/release/`，不会自动上传。

## 许可

DiskBeat 源码采用 [MIT 许可证](LICENSE)。随发行包提供的 .NET、NAudio 等第三方组件适用各自的[许可与声明](licenses/)。历史版本的改动、已知限制和源码留存情况见 [CHANGELOG.md](CHANGELOG.md)。
