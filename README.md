# DiskBeat 1.1.1-updated · 拖动跟随试验版

[下载本版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.1-updated) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [MIT](LICENSE)

## 本版内容

- 拖动时保留上一帧的遮罩与容量条，尝试按窗口位置差移动图层；松手后重新读取磁盘布局。
- 这是 1.1.1 的独立修订包，程序内部版本号仍为 1.1.1，仅提供两种架构的免安装版。
- 已知限制：快速移动时仍可能露出原图标。1.1.2 改用随视图移动的子窗口，1.1.3 进一步恢复拖动中的律动。

## 下载与使用

- 64 位 Windows 选 `win-x64`，32 位系统选 `win-x86`。`portable.zip` 解压后运行 `DiskBeat.exe`。
- 先退出托盘中的旧版，再启动本版。打开「此电脑」的平铺视图并播放音乐。
- `SHA256SUMS.txt` 列出了上面各包的 SHA-256 校验值。GitHub 自动生成的 Source code 压缩包不是可执行程序。

**源码说明：** 本标签根据保留的源码快照整理，主程序 DLL 与该版本免安装包中的原件逐字节一致。

## 从源码构建

在 Windows 上安装 .NET 10 SDK 后运行：

```powershell
dotnet build .\DiskBeat.sln -c Release
dotnet run --project .\tests\DiskBeat.Tests -c Release --no-build
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX64
```

第三方组件的许可与声明见 [licenses](licenses/)。
