# Contributing to DiskBeat · 参与贡献

[English](#english) · [简体中文](#简体中文) · [Issues](https://github.com/antonalley701791ekr-sys/DiskBeat/issues/new/choose)

## 简体中文

不写代码也能帮忙。我们尤其需要不同 **Windows 版本、缩放比例和多屏环境** 的实测结果。请先搜索已有问题，复现同一现象时补充到原讨论。

1. 在「此电脑」选择平铺视图，用 Windows 原生主题播放音乐，确认容量条、文字与盘符对齐。
2. 在「外观」切换到「磁盘乐队」，运行 8 秒无声试演，确认六件乐器都有反应。试演不应从扬声器发声。
3. 拖动、缩放窗口，切换显示器或选中磁盘，再按 `Ctrl + Alt + F9`。确认暂停后看到的是原始磁盘信息。最后从托盘退出。
4. 复现时在「调试与校准」点「预览反馈摘要」，确认内容后可复制到 Issue。请补充安装包类型和复现步骤。无法启动时，手动填写版本、Windows 内部版本号（`winver`）、界面语言和显示缩放。**不要上传录音、完整设置或含个人信息的截图及日志。**

提交代码前，在 Windows 上安装 .NET 10 SDK，运行下方命令。测试是独立的控制台程序，不是 `dotnet test`。修复问题请补回归测试，界面文字请同步更新两种语言的资源。PR 中说明改动、如何验证、还有哪些场景未测。不要提交打包产物或本机配置。

## English

You can help without writing code. Reports from different **Windows builds, display scales and multi-monitor setups** are especially useful. Search existing issues first and add your results to a matching report.

1. Open **This PC → Tiles**. Play music with the Windows theme and check that the bars, labels and drive letters line up.
2. Switch to **Appearance → Disk Band**. Run the eight-second silent rehearsal. Check that all six instruments respond and no sound plays through your speakers.
3. Move and resize Explorer, switch monitors or select a drive. Press `Ctrl + Alt + F9` and check that the original drive information returns. Quit from the tray.
4. While reproducing the problem, select **Diagnostics → Preview report**. Review the text before copying it into an issue. Include the package type and steps to reproduce. If DiskBeat won't start, enter the version, Windows build (`winver`), language and display scale manually. **Do not upload recordings, full settings or unredacted screenshots and logs.**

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

Optional hardware test: with a working playback device, run `dotnet run --project tests/DiskBeat.Tests -c Release --no-build -- --reconnect`. It opens the default output, requests a nonexistent endpoint and verifies recovery. It does not change the Windows default or save audio. / 可选硬件测试：有可用播放设备时运行上述 `--reconnect` 命令，验证默认输出、无效设备和恢复连接。不会修改 Windows 默认设备或保存音频。

When editing diagnostics, keep reports limited to typed status values and counts. Never include raw device or drive information. The clipboard must receive exactly what the user reviewed. / 调整诊断功能时，摘要只允许包含预定的技术字段和计数，不能包含设备和磁盘原始信息。复制内容必须与已预览的文本一致。

## Installer checks · 安装包验证

With PowerShell 7 on Windows, build both architectures and languages, then inspect the MSI databases **without installing anything**. This checks the version and platform, upgrade order, per-user scope and wizard launch condition. / 在 Windows 上用 PowerShell 7 构建四个 MSI，随后以**只读方式**检查版本、架构、升级顺序、当前用户安装范围和完成页启动条件，不会安装应用。

```powershell
.\installer\build.ps1 -Culture zh-CN,en-US
.\installer\test-msi.ps1
```

[Windows installer CI](https://github.com/antonalley701791ekr-sys/DiskBeat/actions/workflows/installer.yml) runs the install and uninstall steps only on a disposable GitHub-hosted Windows runner. It uses a synthetic profile, moves the installation to a folder containing spaces and Chinese characters, switches languages and architectures at the same version, and checks the program, Start menu shortcut and profile after each step. Silent setup does not exercise the interactive wizard. / 安装和卸载实测仅在 GitHub 托管的临时 Windows 环境中运行。使用模拟配置，改装到含空格和中文的目录，同版本切换向导语言和架构，逐步检查程序、开始菜单快捷方式与个人配置。静默安装不能替代交互式向导实测。

## Browser demo · 网页试演

The static demo, unit tests and manual checks need no npm packages or API keys. From the repository root, run these checks with Node 22+ and serve the files over local HTTP (ES modules do not work over `file:`). / 静态试演、单元测试和手动检查都无须安装 npm 依赖或配置密钥。在仓库根目录用 Node 22+ 检查，再通过本地 HTTP 打开，不能直接双击 HTML 文件。

```sh
node --test tests/web/*.test.mjs
node tests/web/serve.mjs
```

- Open the English and Chinese URLs printed by the server. Check both themes at phone and desktop widths. Press Ctrl+C to stop. / 用服务输出的中英文链接检查两种主题和手机、桌面宽度。按 Ctrl+C 停止服务。
- Open the **Manual checks** URL. Expect `PASS` in the tab title. `PASS (silent only)` means Web Audio is unavailable and playback tests were skipped. Repeat with reduced motion. / 打开 **Manual checks** 链接，预期标题为 `PASS`。`PASS (silent only)` 表示缺少 Web Audio，未验证音频播放。开启「减少动态效果」后再试一次。
- The demo starts silent. Click **Play 8s beat** for an audible sample. It should play once and drive the same analyser as a local file. / 网页初始无声。点「试听 8 秒」后应只播放一遍，与本地文件共用同一套频谱分析。桌面版的无声试演不变。
- Use only your own audio for manual testing. Try seeking, replacing a file, and returning to the silent demo. Do not add uploads, remote playback, recording or analytics. / 手动验证请使用自己的音频，测试跳转、切歌和返回无声试演。请勿加入上传、远程播放、录音或统计脚本。

The automated checks start their own local server. The only npm package is a test driver, not part of the site. Chrome (already installed) runs muted and checks real decoding, keyboard and touch playback, reduced motion and file handling. / 自动化检查自行启动本地服务，唯一的 npm 包只用于测试。脚本静音运行已安装的 Google Chrome，检查实际解码、键盘与触屏播放、减少动态效果及文件操作。

```sh
npm --prefix tests/web ci --ignore-scripts --no-audit --no-fund
npm --prefix tests/web test
```

CI checks guide requests, language switches, pinned screenshots and recovery in Chrome and Playwright WebKit. The guide should not fetch screenshots until you scroll to it, apart from the small player preview. To repeat the WebKit checks after `npm ci` (on Linux, CI also uses `--with-deps` for system libraries): / CI 用 Chrome 和 Playwright WebKit 检查指南请求、切换语言、分步截图与异常恢复。除了播放器的小预览，滚到指南前不应下载截图。执行上述 `npm ci` 后可这样复测 WebKit（Linux CI 还用 `--with-deps` 安装系统库）：

```sh
node tests/web/node_modules/playwright-core/cli.js install webkit
npm --prefix tests/web run test:webkit
```

WebKit checks do not test Safari audio. On an actual phone, note the device, OS and browser version, try the beat, pause and replay, then pick a local file and return to the silent demo. / WebKit 检查不能替代 Safari 音频实测。用真机时请记录设备、系统和浏览器版本，试听节拍、暂停、重播，再选择本机音频并返回无声试演。

Regenerate the six instrument rows and small guide images on Windows with the .NET SDK and Pillow. Use a temporary output file for the full-color export. / 在 Windows 上安装 .NET SDK 和 Pillow，先将原始图标导出到临时文件，再生成网页用的六行图标和小尺寸指南图片：

```powershell
dotnet run --project .\tools\ExplorerInspector -c Release -- --web-sprites "$env:TEMP\DiskBeat-poses.png"
python .\tools\web_images.py "$env:TEMP\DiskBeat-poses.png"
```
