# Contributing to DiskBeat · 参与贡献

[English](#english) · [简体中文](#简体中文) · [Issues](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new/choose)

## 简体中文

不写代码也能帮忙。我们尤其需要不同 **Windows 版本、缩放比例和多屏环境** 的实测结果。请先搜索已有问题，复现同一现象时补充到原讨论。

1. 在「此电脑」选择平铺视图，用 Windows 原生主题播放音乐，确认容量条、文字与盘符对齐。
2. 在「外观」切换到「磁盘乐队」，运行 8 秒无声试演，确认六件乐器都有反应。试演不应从扬声器发声。
3. 拖动、缩放窗口，切换显示器或选中磁盘，再按 `Ctrl + Alt + F9`。确认暂停后看到的是原始磁盘信息。最后从托盘退出。
4. 反馈时请写明 DiskBeat 版本、Windows 内部版本号（`winver`）、界面语言、显示缩放和复现步骤。**不要上传录音、完整设置或含个人信息的截图及日志。**

提交代码前，在 Windows 上安装 .NET 10 SDK，运行下方命令。测试是独立的控制台程序，不是 `dotnet test`。修复问题请补回归测试，界面文字请同步更新两种语言的资源。PR 中说明改动、如何验证、还有哪些场景未测。不要提交打包产物或本机配置。

## English

You can help without writing code. Reports from different **Windows builds, display scales and multi-monitor setups** are especially useful. Search existing issues first and add your results to a matching report.

1. Open **This PC → Tiles**. Play music with the Windows theme and check that the bars, labels and drive letters line up.
2. Switch to **Appearance → Disk Band**. Run the eight-second silent rehearsal. Check that all six instruments respond and no sound plays through your speakers.
3. Move and resize Explorer, switch monitors or select a drive. Press `Ctrl + Alt + F9` and check that the original drive information returns. Quit from the tray.
4. Include the DiskBeat version, Windows build (`winver`), UI language, scaling and steps to reproduce. **Do not upload recordings, full settings or unredacted screenshots and logs.**

For a code change, install the .NET 10 SDK on Windows. The test suite is a console program, not a `dotnet test` project. Include regression checks for fixes and update both resource files for UI changes. Describe what changed, how you verified it and what remains untested. Leave build products and local settings out of your PR.

## Build & test · 构建与测试

```powershell
dotnet build .\DiskBeat.sln -c Release
dotnet run --project .\tests\DiskBeat.Tests -c Release --no-build
```

Optional 32-bit check on x64 Windows · 在 64 位 Windows 上验证 32 位进程：

```powershell
dotnet publish .\tests\DiskBeat.Tests -c Release -r win-x86 --self-contained true -o .\artifacts\tests-x86
.\artifacts\tests-x86\DiskBeat.Tests.exe
```

Look for `PASS` and the process bitness. These offline checks use synthetic signals and off-screen rendering. They do not verify a live Explorer window. / 检查末行的 `PASS` 与进程位数。离线测试使用模拟信号与离屏绘制，不能替代真实资源管理器实测。
