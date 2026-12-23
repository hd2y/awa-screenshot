# 轻截图 · AwAScreenshot

基于 AwAUI 0.3.8、.NET 11、C# 15 和 NativeAOT 的桌面截图工具。使用原生窗口和纯 C# `DrawingSurface`，不依赖浏览器。拖动时只重绘画布；标注按原始像素记录，预览和导出共用一套绘制逻辑。

## 下载与安装

从 [GitHub Releases](https://github.com/hd2y/awa-screenshot/releases) 下载对应系统和 CPU 架构的包。Windows 和 macOS 包未使用开发者证书签名，macOS 也未公证。系统可能显示安全提示，请确认来源后再安装。

| 系统 | x64 | ARM64 |
| --- | --- | --- |
| Windows | 便携 ZIP 或安装程序 `setup.exe` | 便携 ZIP 或安装程序 `setup.exe` |
| macOS | Intel DMG | Apple Silicon DMG |
| Linux | `.tar.xz` 或 `.deb` | `.tar.xz` 或 `.deb` |

Windows 便携版解压后运行 `AwAScreenshot.exe`；macOS 打开 DMG，将应用拖至「应用程序」；Linux 解压后运行 `./AwAScreenshot`，或用 `sudo apt install ./AwAScreenshot-v版本-linux-架构.deb` 安装后运行 `awa-screenshot`。每次发布附带 `SHA256SUMS.txt`，可使用 `Get-FileHash`、`shasum -a 256` 或 `sha256sum` 核对文件。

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
6. Windows 滚动截图请在主屏框选可滚动内容，避开固定栏、视频、悬浮按钮和滚动条。在添加标注之前点击工具栏里的向下滚动图标。程序会把指针移到选区中心，自动向下滚动，移动鼠标可停止。遇到重复图案、动态内容或无法确认重叠时会停止。上限为 40 次滚动、16000 像素高度或 2400 万像素。回到编辑器后可检查、标注和导出长图。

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
- **macOS**：调用系统 `/usr/sbin/screencapture` 抓取主显示器。首次运行需在「系统设置 → 隐私与安全性 → 屏幕与系统录音」中允许启动程序或终端录屏，修改后重新启动。未授权时系统可能只返回壁纸。
- **Linux X11**：安装 `gnome-screenshot`、KDE `spectacle` 或提供 `import` 的 ImageMagick 之一。推荐 Ubuntu/Debian：`sudo apt install imagemagick fonts-noto-cjk zenity`。X11 剪贴板依赖持有者进程，粘贴之前请保持应用运行。
- **Linux Wayland**：按桌面环境选择 `grim`（支持 screencopy 的合成器）、`gnome-screenshot` 或 `spectacle`，并安装 `wl-clipboard` 作为图片复制后备。需允许合成器抓屏。全局快捷键、窗口定位与置顶由合成器决定，部分环境不支持。无可用文件选择器时可用快速保存。

Linux 捕获范围由所用工具决定；多显示器合成画面会等比缩放到一个编辑窗口，并非跨屏覆盖。macOS 和 Linux 的临时抓屏 PNG 读取后自动删除。应用不上传截图。Linux 和 macOS 的更新检查使用系统 `/usr/bin/curl`，Linux 如缺少该命令，请安装 `curl`。

## 开发与发布

安装 .NET 11 SDK，在仓库根目录运行：

```sh
dotnet build
dotnet run --project Snap.Desktop -c Release
dotnet run --project Snap.Tests -c Release
```

图形驱动有兼容性问题时可追加 `-- --software`。测试程序使用内存位图，验证反向框选、边界、调整尺寸、撤销、指针取消和 PNG 像素，不需要显示服务器。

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

维护者发布新版本时，先修改 `Snap.Desktop/Snap.Desktop.csproj` 的 `Version`（格式 `X.Y.Z`；预发布版本使用 `X.Y.Z-beta.N`）并提交到 `main`，确认 CI 成功后，在对应提交上创建并推送同名版本标签（如正式版 `v1.0.0` 或预发布版 `v1.0.0-beta.1`）。只有通过版本校验的标签推送会在六个构建任务和下载内容校验全部通过后使用 `GITHUB_TOKEN` 创建 Release（带连字符的版本自动标记为 Pre-release），附上十个包、SHA-256 清单和自动生成的更新记录。无需在仓库中添加个人令牌。

### 源码结构

- `Snap/`：启动页、截图编辑器、标注模型和贴图。
- `Snap.Desktop/`：桌面入口、三平台抓屏和 Wayland 剪贴板后备。
- `Snap.Tests/`：无额外测试框架依赖的回归检查。

## 许可证

[MIT](LICENSE) © 2026 hd2y。依赖许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
