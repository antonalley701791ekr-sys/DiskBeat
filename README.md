# DiskBeat 1.0.0 · 首个归档版本 · 让磁盘容量条随音乐律动

[下载本版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.0.0) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [MIT](LICENSE)

## 本版内容

- 在 Windows 资源管理器「此电脑」的平铺视图中，用系统播放的声音驱动容量条和可用空间数字。
- 提供音乐频谱、左右声道、波浪和空间守恒等 10 种模式，支持按盘分配频段和调整灵敏度。
- 提供虚拟磁盘显示、非磁盘设备遮罩、托盘控制和手动校准。虚拟磁盘不会挂载卷或写入磁盘。
- 本版仅存档了 x64 免安装版，没有 x86 或 MSI。

## 下载与使用

- 下载 `DiskBeat-1.0.0-win-x64-portable.zip`，解压后运行 `DiskBeat.exe`。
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
