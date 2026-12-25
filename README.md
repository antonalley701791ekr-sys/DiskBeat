# DiskBeat 1.1.0 · 独立虚拟盘容量与双架构安装包

[下载本版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.0) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [MIT](LICENSE)

## 本版内容

- 每块虚拟磁盘可单独设置容量（1–65536 GB），未单独设置的盘继续使用共享值。
- 音乐停止时，实体盘恢复真实容量，虚拟盘保留配置的静态显示；调整虚拟盘数量时复用已有遮罩。
- 新增 x86 构建和按用户安装的 MSI，x64、x86 均提供免安装版和安装版。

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
