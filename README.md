# DiskBeat 1.1.2 · 拖动时让遮罩紧跟资源管理器

[下载本版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.2) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [MIT](LICENSE)

## 本版内容

- 将遮罩、实体盘容量条和虚拟盘绑定到资源管理器内容区，由 Windows 一起移动和裁剪，不再用定时器追赶窗口。
- 用内容区内的相对位置复用图层。丢弃移动前发起的过期布局读取，避免在长距离移动或松手时错误清除遮罩。
- 已知限制：拖动中会暂时保持上一帧。需要边拖动边播放动画请使用 1.1.3。

## 下载与使用

- 64 位 Windows 选 `win-x64`，32 位系统选 `win-x86`。`portable.zip` 解压后运行 `DiskBeat.exe`。
- 需要开始菜单快捷方式时选 `.msi` 安装包。两种方式任选其一。
- 先退出托盘中的旧版，再启动本版。打开「此电脑」的平铺视图并播放音乐。
- `SHA256SUMS.txt` 列出了上面各包的 SHA-256 校验值。GitHub 自动生成的 Source code 压缩包不是可执行程序。

**源码说明：** 本标签根据保留的源码和发行文件复原，测试按该版本行为整理，不是原始 Git 提交。x64、x86 免安装版内的 `DiskBeat.dll` 均与复原代码编译的主程序 DLL 逐字节一致。

## 从源码构建

在 Windows 上安装 .NET 10 SDK 后运行：

```powershell
dotnet build .\DiskBeat.sln -c Release
dotnet run --project .\tests\DiskBeat.Tests -c Release --no-build
dotnet publish .\src\DiskBeat -c Release -p:PublishProfile=WinX64
```

第三方组件的许可与声明见 [licenses](licenses/)。
