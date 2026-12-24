# 轻截图 · AwAScreenshot

**AwAUI 24 小时 AI 造物赛参赛作品** · [@hd2y](https://github.com/hd2y) · #AwAUI24H

轻截图是一款用纯 C# 和 [AwAUI](https://github.com/AwAUI/AwAUI) 开发的桌面截图工具，支持 Windows、macOS 和 Linux。框选后可以直接画箭头、改文字、遮挡敏感信息，也可以向下滚动截取长图。按 Enter 复制结果，或点击图钉把截图贴在桌面上，方便边看边操作。

[下载最新版](https://github.com/hd2y/awa-screenshot/releases/latest) · [从源码运行](#从源码运行) · [使用说明](#使用) · [查看构建结果](https://github.com/hd2y/awa-screenshot/actions/workflows/desktop.yml)

## 界面截图

![轻截图编辑器展示如何从主界面进入设置并录制快捷键，保存目录已用马赛克遮挡，底部为标注工具栏](docs/editor.png)

图中的示例用轻截图标注了自己的操作步骤。点击左侧「设置」，再点击右侧「录制快捷键」，按下想用的组合键即可。图中选用的是 Snipaste 的 F1 预设。

[主界面原图](docs/launcher.png) · [设置页原图](docs/settings.png) · [标注示例原图](docs/editor.png)

以上截图由 AwAUI.Headless 渲染 v1.1.0 的实际界面组件。编辑器示例将主界面和设置页并排作为底图，矩形、箭头和马赛克均由应用绘制。

## 从源码运行

安装 [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)，在图形桌面的终端中运行以下命令。Linux 用户请先按[运行环境](#运行环境)安装抓屏工具。

```sh
git clone https://github.com/hd2y/awa-screenshot.git
cd awa-screenshot
dotnet run --project Snap.Desktop -c Release -- --show
```

`--show` 会直接打开主窗口。点击「开始截图」，拖动框选一块区域，画一条箭头，按 Enter 后即可粘贴到聊天窗口或图片编辑器中。截图在本地处理。

## 下载与安装

从 [GitHub Releases](https://github.com/hd2y/awa-screenshot/releases) 下载对应系统和 CPU 架构的包。Windows 包未签名。自 v1.1.0 起，macOS 发布包使用固定自签名证书，未经 Apple Developer ID 签名和公证。首次从旧版切换可能需重新授权录屏。系统可能显示安全提示，请确认来源后再安装。

| 系统 | x64 | ARM64 |
| --- | --- | --- |
| Windows | 便携 ZIP 或安装程序 `setup.exe` | 便携 ZIP 或安装程序 `setup.exe` |
| macOS | Intel DMG | Apple Silicon DMG |
| Linux | `.tar.xz` 或 `.deb` | `.tar.xz` 或 `.deb` |

Windows 便携版解压后运行 `AwAScreenshot.exe`；macOS 打开 DMG，将应用拖至「应用程序」；Linux 解压后运行 `./AwAScreenshot`，或用 `sudo apt install ./AwAScreenshot-v版本-linux-架构.deb` 安装后运行 `awa-screenshot`。每次发布附带 `SHA256SUMS.txt`，可使用 `Get-FileHash`、`shasum -a 256` 或 `sha256sum` 核对文件。

### 后台运行、登录启动和托盘

在「设置」中切换登录启动、静默启动和关闭行为。登录启动默认关闭，只影响当前用户；开启后下次图形登录以 `--tray` 启动，不会在手动退出后自动重启。静默启动控制不带参数的普通启动。macOS / Linux 没有设置文件时先显示主窗口。需要彻底退出时使用菜单或设置页的「退出程序」。

- **macOS**：点击菜单栏图标可截图、贴出剪贴板图片、显示主界面、打开设置或退出。关闭窗口默认保留后台快捷键；点击 Dock 图标可重新打开。登录项为 `~/Library/LaunchAgents/com.github.hd2y.awa-screenshot.plist`，系统设置需允许后台项目。请先安装到「应用程序」，不要从 DMG 开启登录启动。
- **Linux**：支持 StatusNotifierItem / DBusMenu 的桌面可使用托盘。GNOME 可能需要 AppIndicator 扩展。用 `dbus-send`（Debian 的 `dbus-bin`）检测托盘宿主；未检测到时关闭默认最小化，避免无法找回。登录项为 `$XDG_CONFIG_HOME/autostart/awa-screenshot.desktop`（默认 `~/.config/autostart`）。移动可执行文件后请关闭再开启登录启动。
- **命令行**：`--show` 显示窗口，`--tray` 后台启动，`--capture` 开始截图，`--paste` 贴出剪贴板图片，`--settings` 打开设置。已有实例时将操作交给该实例。Wayland 不支持全局快捷键时可在桌面自定义快捷键中绑定 `awa-screenshot --capture`（便携版改用绝对路径）。DEB 安装后也可使用应用启动器右键菜单。

### Windows 托盘与设置

从旧版 Inno Setup 安装包升级时，请先从托盘退出，再卸载旧版，个人设置和截图会保留。新版 NSIS 安装结束后打开主窗口。之后默认静默启动，左键点击托盘图标截图，右键可进入设置、贴出剪贴板图片或完全退出。再次启动可唤起已有窗口。最小化和关闭默认隐藏窗口，在设置里可把关闭改为退出。登录启动默认关闭，开启后仅对当前 Windows 用户生效。命令行参数 `--show` 和 `--tray` 分别用于显示主界面和静默启动。

默认使用 **Alt+A**。如已被占用，会尝试 **Ctrl+Shift+F8** 并提示。设置页提供微信、QQ、Snipaste 预设，也可点「录制快捷键」后直接按组合键，Esc 取消。预设、录制和开关即时生效，目录和文件名在回车或移开焦点后应用。冲突或写入失败时保留原设置并提示原因。设置保存在 `%LOCALAPPDATA%\AwAScreenshot\settings.txt`。

「检查更新」查询本仓库的 GitHub Releases。预发布版也检查预发布标签，正式版仅检查正式版本。出现新版本时再次点击打开对应发布页。下载并核对安装包后，先从托盘退出旧版，再运行安装包。

## 使用

1. 打开主界面后选择立即、3 秒或 5 秒，点击「开始截图」。全局快捷键注册成功时会显示在按钮上：Windows / Linux 为 **Alt+A**，macOS 为 **Control+Command+A**。快捷键被占用或桌面不支持时使用按钮。
2. 在冻结的桌面上拖动框选。框选前可查看放大镜和十六进制色值。拖动八个控制点调整范围，使用移动工具拖动选区。点击选区外并重新框选会清除当前标注。
3. 使用矩形、椭圆、箭头、画笔、马赛克或文字工具。文字工具先点击选区中的插入位置，再输入文字，Enter 确认，Esc 放弃输入。选中马赛克后可以切换「像素化」「模糊」「黑色遮挡」。前两种效果仅适合视觉弱化。遮盖敏感信息时请使用黑色遮挡，并检查导出的图片。
4. 绿色对勾复制图片，软盘图标快速保存，下载图标另存 PNG，图钉生成无边框贴图。贴图左键拖动、滚轮缩放、右键关闭。也可直接从主窗口或托盘贴出剪贴板图片。
5. 使用调色盘选择自定义颜色，减号和加号改变笔宽或字号。使用任何工具时，点击已有线条、文字或遮挡区域即可选中并拖动。按住 Alt 可在已有标注上绘制。滚轮调节笔宽、字号或马赛克强度，方向键微调位置，Shift 加方向键每次移动 10 个像素，Delete 删除。矩形、椭圆、箭头和马赛克可拖动两个端点改变形状。双击已输入的文字可重新编辑。
6. 滚动截图请在主屏框选可滚动内容，避开固定栏、视频、悬浮按钮和滚动条。在添加标注之前点击工具栏里的向下滚动图标。Windows 会把指针移到选区中心，自动向下滚动，移动鼠标可停止。macOS / Linux 无需模拟输入：倒计时中按 Esc 取消。等编辑器隐藏后，在选区内手动缓慢向下滚动，首次等待最多 8 秒，拼接后停留约 3 秒完成。也可再次按截图快捷键或用托盘菜单提前结束。macOS 在选区外有足够空间时会显示进度条和「完成」「取消」按钮。期间请勿切换窗口；需要允许连续抓屏。遇到重复图案、动态内容或无法确认重叠时会停止。上限为 40 次滚动、16000 像素高度或 2400 万像素。
7. 长图预览与标注：macOS 使用居中窗口。底部工具栏固定，滚轮、触控板、右侧滚动条或 Page Up / Page Down 翻阅，Home / End 跳到首尾。点击右上角按钮或按空格切换全图和适宽视图。Alt / Option + 滚轮调整笔宽。切换视图不改变导出像素，按 Enter 复制。

文件名模板支持 `{date}`（年月日）、`{time}`（时分秒）和 `{ms}`（毫秒）。扩展名自动补齐。快速保存遇到同名文件会追加编号。

| 操作 | 快捷键（macOS 将 Ctrl 换为 Command） |
| --- | --- |
| 选中整张截图 | Ctrl+A |
| 撤销上一笔 | Ctrl+Z |
| 复制选区 | Enter、Ctrl+C、移动模式下双击选区 |
| 另存 PNG | Ctrl+S |
| 快速保存到设置目录，默认使用系统图片目录 | Ctrl+Shift+S |
| 重新选择 / 取消截图 | 右键或 Esc 先取消对象选择，再右键重选或 Esc 退出 |

## 运行环境

- **Windows**：使用 Win32 GDI 读取主显示器，无需额外抓屏工具。
- **macOS**：调用系统 `/usr/sbin/screencapture` 抓取主显示器。截图面板直接覆盖当前桌面空间（含全屏 Safari），不另外创建全屏桌面。首次运行需在「系统设置 → 隐私与安全性 → 屏幕与系统录音」中允许启动程序或终端录屏，修改后重新启动。未授权时系统可能只返回壁纸。
- **Linux X11**：安装 `gnome-screenshot`、KDE `spectacle` 或提供 `import` 的 ImageMagick 之一。推荐 Ubuntu/Debian：`sudo apt install imagemagick fonts-noto-cjk zenity`。X11 剪贴板依赖持有者进程，粘贴之前请保持应用运行。
- **Linux Wayland**：按桌面环境选择 `grim`（支持 screencopy 的合成器）、`gnome-screenshot` 或 `spectacle`，并安装 `wl-clipboard` 作为图片复制和贴图后备。需允许合成器抓屏。全局快捷键、窗口定位与置顶由合成器决定，部分环境不支持。无可用文件选择器时可用快速保存。

Linux 捕获范围由所用工具决定；多显示器合成画面会等比缩放到一个编辑窗口，并非跨屏覆盖。macOS 和 Linux 的临时抓屏 PNG 读取后自动删除。应用不上传截图。Linux 和 macOS 的更新检查使用系统 `/usr/bin/curl`，Linux 如缺少该命令，请安装 `curl`。

## 技术亮点

- **可编辑标注**。用 AwAUI 的 `DrawingSurface` 绘制选区和工具栏。标注对象按原图像素保存，预览和 PNG 导出共用绘制逻辑。使用画笔时也能直接拖动已有箭头。[编辑器](Snap/Editor.cs) · [标注模型](Snap/Document.cs)
- **滚动截图**。比较相邻画面的重叠区域，只追加新出现的内容。遇到无法可靠对齐的重复图案会停止拼接。长图可切换适宽视图和全图预览。[拼接逻辑](Snap/Scrolling.cs) · [长图预览](Snap/LongPreview.cs)
- **桌面集成**。用 C# 组件、响应式状态和 CSS 构建主界面。通过 AwAUI 的窗口、托盘、全局快捷键和剪贴板服务连接桌面环境，贴图使用独立置顶窗口。[主界面](Snap/Launcher.cs) · [贴图](Snap/Pin.cs)
- **跨平台发布**。使用 NativeAOT 分别构建 Windows、macOS、Linux 的 x64 和 ARM64 版本。CI 检查包内文件、程序架构以及安装包与便携包内的程序是否一致。[构建工作流](.github/workflows/desktop.yml) · [包校验](packaging/verify.py)

## AI 辅助开发与第三方依赖

本项目使用 **OpenAI Codex（GPT）** 辅助需求梳理、界面设计、C# 实现、回归测试和跨平台打包。开发者负责功能取舍、实际试用和验收反馈。

| 依赖或工具 | 用途 |
| --- | --- |
| [AwAUI](https://github.com/AwAUI/AwAUI) 0.3.8 | `AwAUI` 提供组件、绘图和文本能力，`AwAUI.Desktop.App` 提供桌面入口与平台后端 |
| `AwAUI.DevTools` 0.3.8 | 仅在 Debug 构建中启用调试面板 |
| `AwAUI.Headless` 0.3.8 | 生成本页界面截图，不随应用发布 |
| [.NET 11](https://github.com/dotnet/runtime) 与 C# 15 | 应用开发、测试和 NativeAOT 编译 |
| [NSIS 3](https://nsis.sourceforge.io/) | 制作 Windows 安装程序 |

各平台的抓屏、剪贴板和更新检查工具见[运行环境](#运行环境)。依赖许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。

## 开发与发布

在仓库根目录构建并运行回归测试。

```sh
dotnet build Snap.slnx -c Release
dotnet run --project Snap.Tests -c Release
```

图形驱动有兼容性问题时可追加 `-- --software`。v1.1.0 的[测试程序](Snap.Tests/Program.cs)包含 85 项检查，覆盖框选、标注、PNG 像素、设置回退、快捷键、滚动拼接和长图预览，不需要显示服务器。

NativeAOT 需在目标系统发布。Windows 需要 Visual Studio C++ 桌面开发工具及 Windows SDK，macOS 需要 Xcode 命令行工具，Ubuntu 需要 `clang zlib1g-dev`。按本机选择一条：

```sh
dotnet publish Snap.Desktop -c Release -r win-x64   -o artifacts/win-x64
dotnet publish Snap.Desktop -c Release -r osx-arm64 -o artifacts/osx-arm64
dotnet publish Snap.Desktop -c Release -r osx-x64   -o artifacts/osx-x64
dotnet publish Snap.Desktop -c Release -r linux-x64 -o artifacts/linux-x64
```

输出为 `AwAScreenshot.exe` 或 `AwAScreenshot`，不需要另装 .NET 运行时。ARM64 的 Windows 和 Linux 分别使用 `win-arm64` 和 `linux-arm64`。

### 按平台精简打包

Release 使用 NativeAOT、完整裁剪、软件渲染和目标架构对应的 AwAUI 桌面后端，不随包分发 .NET 运行时安装器或调试符号。Windows 使用 NSIS 3 的 solid LZMA。Linux 使用 strip、XZ 和 DEB，macOS 使用 ULMO 格式 DMG。具体命令见 `.github/workflows/desktop.yml`。Windows 本地构建示例

```powershell
dotnet publish Snap.Desktop -c Release -r win-x64 -o artifacts/publish
$version = dotnet msbuild Snap.Desktop -getProperty:Version -p:Configuration=Release
New-Item -ItemType Directory -Force artifacts/packages
& "${env:ProgramFiles(x86)}\NSIS\makensis.exe" "/DAppVersion=$version" /DRID=win-x64 packaging/windows.nsi
```

### 自动发版

[Desktop NativeAOT](.github/workflows/desktop.yml) 在 `main` 推送、PR、手动触发和 `v*` 标签推送时运行。各系统分别执行回归检查、NativeAOT 编译和打包，每个安装包和便携包独立上传，保留 14 天。直接点击对应文件即可下载。macOS 的两个架构都在 Intel 构建机上编译并检查架构。构建通过不等同于图形桌面、权限和快捷键实机验证。

macOS 签名：推送 `main` 或 `v*` 标签时，从 GitHub Actions Secrets `MACOS_P12_BASE64`（加密 PKCS#12 的 Base64）和 `MACOS_P12_PASSWORD` 导入临时钥匙串。`packaging/sign-macos.sh` 固定证书指纹和应用标识，签名失败则停止发布。请离线备份原证书和私钥，不要随版本重新生成或提交到仓库。更换证书可能需要重新授权。PR、手动工作流和默认本地打包采用 ad-hoc，不能保证升级后沿用授权。

维护者发布新版本时，先修改 `Snap.Desktop/Snap.Desktop.csproj` 的 `Version`（格式 `X.Y.Z`；预发布版本使用 `X.Y.Z-beta.N`）并提交到 `main`，确认 CI 成功后，在对应提交上创建并推送同名版本标签（如正式版 `v1.0.0` 或预发布版 `v1.0.0-beta.1`）。只有通过版本校验的标签推送会在六个构建任务和下载内容校验全部通过后使用 `GITHUB_TOKEN` 创建 Release（带连字符的版本自动标记为 Pre-release），附上十个包、SHA-256 清单和自动生成的更新记录。无需在仓库中添加个人令牌。

### 源码结构

- `Snap/`：启动页、截图编辑器、标注模型和贴图。
- `Snap.Desktop/`：桌面入口、三平台抓屏和 Wayland 剪贴板后备。
- `Snap.Tests/`：无额外测试框架依赖的回归检查。

## 许可证

[MIT](LICENSE) © 2026 hd2y。依赖许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
