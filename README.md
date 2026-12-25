# DiskBeat 1.1.1 · 改善窗口切换时的遮罩稳定性

[下载本版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases/tag/v1.1.1) · [所有版本](https://github.com/antonalley701791ekr-sys/DiskBeat/releases) · [MIT](LICENSE)

## 本版内容

- 改进资源管理器与其他应用切换时的图层顺序，减少重新激活窗口时网盘、光驱图标短暂露出的情况。
- 免安装版在焦点切换后短时保留已验证的布局，避开资源管理器暂时返回不完整列表的时段。
- 历史构建说明：本版 MSI 早于同版本的免安装版生成，两者内容不完全相同。后续的拖动修订另见 1.1.1-updated。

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
