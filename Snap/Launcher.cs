using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;

namespace Snap;

public sealed partial class Launcher : Component
{
    public Func<Bitmap> Capture { get; set; } = null!;
    public Func<Bitmap, Task<bool>>? ClipboardFallback { get; set; }
    public Func<Task<Bitmap?>>? PasteFallback { get; set; }
    readonly State<string> status = new("拖动框选，双击选区复制");
    readonly State<int> delay = new(0);
    readonly State<bool> registered = new(false);
    GlobalHotKeyRegistration? shortcut;
    bool capturing;
    Editor? activeEditor;
    public Action<Window, bool>? PresentPanel { get; set; }

    void ScrollMode(bool collecting)
    {
        if (tray?.Menu is not { } menu) return;
        menu.Items[0].Text = collecting ? "结束滚动并预览" : "开始截图";
        if (collecting) menu.Items.Insert(1, new NativeMenuItem("取消滚动", () => activeEditor?.EndScroll(true)));
        else menu.Items.RemoveAt(1);
        menu.NotifyChanged();
    }

    public Bitmap Logo { get; set; } = null!;
    public IReadOnlyList<string> Arguments { get; set; } = [];
    public string VersionName { get; set; } = "";
    Preferences prefs = new();
    TrayIcon? tray;
    bool quitting;
    bool hasTray;
    static string TrayHint => OperatingSystem.IsMacOS() ? "轻截图 · 点击打开菜单" : "轻截图 · 左键截图，右键菜单";

    public void Dispatch(IReadOnlyList<string> args)
    {
        HostWindow?.Host?.Dispatcher?.Post(() =>
        {
            if (HostWindow is not { IsClosed: false }) return;
            if (args.Contains("--capture")) Start();
            else if (args.Contains("--paste")) Paste();
            else if (args.Contains("--settings")) OpenSettings();
            else if (!args.Contains("--tray") || args.Contains("--show")) Reveal();
        });
    }

    void Quit()
    {
        // Let the native menu finish dispatching (including the D-Bus reply) before disposal.
        if (HostWindow is not { } home || quitting) return;
        quitting = true;
        home.Host!.Dispatcher!.Post(home.Close);
    }

    public void Reveal()
    {
        HostWindow?.Host?.Dispatcher?.Post(() =>
        {
            if (HostWindow is not { IsClosed: false } home || capturing) return;
            home.WindowState = WindowState.Normal;
            home.BringToFront();
        });
    }

    GlobalHotKeyRegistration Register(Preferences value) =>
        Platform.HotKeys.Register(value.Gesture(), Start) ?? throw new InvalidOperationException("快捷键已被占用或系统不支持");

    protected override void OnMount()
    {
        bool error = false;
        try { prefs = Preferences.Read(); }
        catch { error = true; status.Value = "设置读取失败，已使用默认值"; }
        if (Platform.HotKeys.IsSupported)
        {
            try { shortcut = Register(prefs); registered.Value = true; }
            catch
            {
                error = true;
                status.Value = "快捷键不可用，请在设置中更换";
                if (prefs.Shortcut == new Preferences().Shortcut)
                {
                    var fallback = prefs with { Shortcut = "Ctrl+Shift+F8" };
                    try
                    {
                        shortcut = Register(fallback);
                        registered.Value = true;
                        prefs = fallback;
                        status.Value = "默认快捷键不可用，已临时使用 Ctrl+Shift+F8";
                    }
                    catch { /* Both gestures unavailable. Keep the tray capture action. */ }
                }
            }
        }
        else if (OperatingSystem.IsLinux() && !error)
            status.Value = "可在桌面快捷键中绑定 awa-screenshot --capture";
        var home = HostWindow!;
        home.Deactivated += _ =>
        {
            recording.Value = false;
            if (settings.Peek()) { CommitField(true); CommitField(false); }
        };
        if (Platform.Tray.IsSupported)
        {
            try
            {
                tray = Platform.Tray.Create();
                tray.Icon = Logo;
                tray.ToolTip = error ? "轻截图 · " + status.Peek() : TrayHint;
                tray.Menu = new NativeMenu { Items =
                {
                    new NativeMenuItem("开始截图", Start),
                    new NativeMenuItem("贴出剪贴板图片", Paste),
                    NativeMenuItem.Separator(),
                    new NativeMenuItem("主界面", () => { LeaveSettings(); Reveal(); }),
                    new NativeMenuItem("设置", OpenSettings),
                    new NativeMenuItem("退出", Quit)
                }};
                tray.ClickBehavior = OperatingSystem.IsMacOS() ? TrayIconClickBehavior.ClickOpensMenu
                    : TrayIconClickBehavior.ClickOpensActionRightClickOpensMenu;
                tray.Clicked += Start;
                tray.IsVisible = true;
                hasTray = DesktopSession.HasTrayHost();
            }
            catch { tray?.Dispose(); tray = null; }
        }
        if (!hasTray && !error) status.Value = "无可用托盘，关闭到后台时将最小化";
        void Background()
        {
            if (hasTray) home.Hide();
            else home.WindowState = WindowState.Minimized;
        }
        home.ClosingRequested += e =>
        {
            if (!quitting && prefs.CloseToTray && e.Reason == WindowCloseReason.UserClosing)
            {
                e.Cancel = true;
                Background();
            }
        };
        home.StateChanged += w => { if (hasTray && w.WindowState == WindowState.Minimized) w.Hide(); };
        if (Arguments.Any(a => a is "--settings" or "--capture" or "--paste")) Dispatch(Arguments);
        else if (DesktopSession.StartHidden(Arguments.Contains("--show"), Arguments.Contains("--tray"),
            prefs.Silent, OperatingSystem.IsWindows() || Preferences.Configured, error))
            home.Host!.Dispatcher!.Post(Background);
    }

    protected override void OnUnmount()
    {
        tray?.Dispose();
        shortcut?.Dispose();
    }

    async void Paste()
    {
        if (capturing || HostWindow is not { } home) return;
        var ui = new UIThread(home.Host!.Dispatcher!);
        try
        {
            var image = await Platform.Clipboard.GetImageAsync();
            if (image == null && PasteFallback != null) image = await PasteFallback();
            await ui;
            if (image == null) throw new InvalidOperationException("剪贴板中没有图片");
            if (home.IsClosed) { image.Dispose(); return; }
            Editor.ShowPin(image, null, 1);
            if (hasTray) home.Hide();
        }
        catch (Exception ex) { await ui; status.Value = ex.Message; Reveal(); }
    }

    async void Start()
    {
        if (recording.Peek()) { recording.Value = false; feedback.Value = "快捷键未更改"; return; }
        var home = HostWindow;
        if (capturing) { activeEditor?.EndScroll(); return; }
        if (home == null) return;
        var ui = new UIThread(home.Host!.Dispatcher!);
        capturing = true;
        bool minimized = home.WindowState == WindowState.Minimized;
        bool restore = !hasTray;
        try
        {
            home.Hide();
            await Task.Delay(Math.Max(230, delay.Peek() * 1000));
            using var image = await Task.Run(Capture);
            await ui;
            if (home.IsClosed) return;
            var bounds = home.Screens?.Primary.Bounds ?? new Rect(0, 0, image.Width, image.Height);
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var overlay = new Window(new WindowOptions
            {
                Title = "框选截图",
                Decorations = WindowDecorations.None,
                Position = bounds.TopLeft,
                Size = bounds.Size,
                State = OperatingSystem.IsMacOS() ? WindowState.Normal : WindowState.FullScreen,
                CanActivate = !OperatingSystem.IsMacOS(),
                Resizable = false,
                Topmost = true,
                ShowInTaskbar = false
            })
            {
                Content = activeEditor = new Editor
                {
                    Config = prefs, Capture = Capture, ClipboardFallback = ClipboardFallback,
                    Doc = new Document(image), Finished = message => status.Value = message,
                    PresentPanel = PresentPanel, ScrollMode = ScrollMode,
                    StopGesture = registered.Peek() ? prefs.Shortcut : null
                }
            };
            overlay.Closed += _ => done.TrySetResult();
            overlay.Show();
            if (PresentPanel != null) PresentPanel(overlay, true);
            else overlay.Activate();
            await done.Task;
        }
        catch (Exception ex) { await ui; restore = true; minimized = false; status.Value = "截图失败：" + ex.Message; }
        finally
        {
            await ui;
            activeEditor = null;
            capturing = false;
            if (!home.IsClosed && restore)
            {
                if (minimized) { home.Show(); home.WindowState = WindowState.Minimized; }
                else home.BringToFront();
            }
        }
    }

    protected override string GlobalStyleSheet => """
        .row { display:flex; flex-direction:row; width:100%; align-items:center; gap:8px; }
        .small { flex:1; height:34px; color:#12684d; background:#edf8f3; border:0; border-radius:7px; font-size:13px; cursor:pointer; }
        .small:hover { background:#d7f3e6; }
        .field { width:100%; height:35px; padding:5px 9px; color:#182a26; background:white; border:1px solid #bad3cb; border-radius:6px; font-size:14px; }
        .config { width:100%; height:100%; background:white; padding:20px 26px; display:flex; flex-direction:column; gap:10px; }
        .home { width:100%; height:100%; background:#ffffff; color:#182a26; display:flex; flex-direction:column; align-items:center; padding:28px 30px 12px; }
        .art { width:100%; height:132px; border-radius:16px; background:#edf9f4; }
        .title { font-weight:700; font-size:24px; margin-top:22px; }
        .status { color:#687d77; font-size:13px; height:56px; text-align:center; padding-top:5px; }
        .delay { width:100%; display:flex; flex-direction:row; align-items:center; justify-content:space-between; margin-bottom:16px; }
        .caption { font-size:14px; color:#394c47; }
        .tabs { display:flex; flex-direction:row; background:#f1f4f3; padding:3px; border-radius:9px; }
        .tab { background:transparent; color:#5d706a; width:63px; height:29px; border:0; font-size:13px; border-radius:7px; cursor:pointer; }
        .tab:hover { color:#009750; }
        .chosen { background:white; color:#039753; font-weight:600; box-shadow:0px 1px 3px #00000014; }
        .start { width:100%; height:48px; background:#07b960; border:0; border-radius:11px; display:flex; flex-direction:row; align-items:center; justify-content:center; gap:14px; color:white; cursor:pointer; }
        .start:hover { background:#06a958; }
        .start:active { background:#05944d; }
        .action { font-size:16px; font-weight:600; color:white; }
        .key { color:white; border:1px solid #ffffff75; padding:2px 7px; border-radius:5px; font-size:12px; }
        """;

    Button Tab(int seconds) => new(seconds == 0 ? "立即" : $"{seconds} 秒")
    {
        Class = delay.Value == seconds ? "tab chosen" : "tab",
        OnClick = _ => delay.Value = seconds
    };

    protected override Node Build() => settings.Value ? Settings() : new Div
    {
        Class = "home",
        Children =
        [
            new DrawingSurface(Illustration) { Class = "art" },
            new Text("轻截图") { Class = "title" },
            new Text(status.Value) { Class = "status" },
            new Div { Class = "delay", Children = [new Text("截图延时") { Class = "caption" },
                new Div { Class = "tabs", Children = [Tab(0), Tab(3), Tab(5)] }] },
            new Button { Class = "start", OnClick = _ => Start(), Children =
                [new Text("开始截图") { Class = "action" }, registered.Value ?
                  new Text(prefs.Shortcut) { Class = "key" } : new Text("")] },
            new Div { Class = "row", Style = "margin-top:18px;", Children =
                [Small("剪贴板贴图", Paste), Small("设置", OpenSettings), Small("检查更新", CheckUpdate)] },
            new Text(update.Value.Length > 0 ? update.Value : $"v{VersionName}  ·  框选后可标注、滚动截图或贴图") { Class = "status" }
        ]
    };

    static void Illustration(DrawingSurfacePaintContext ctx)
    {
        var dc = ctx.DrawingContext;
        dc.Save();
        dc.Translate(ctx.ContentBox.Center.X, ctx.ContentBox.Center.Y);
        for (int x = -10; x <= 10; x++)
            for (int y = -3; y <= 3; y++) dc.FillCircle(new Point(x * 16, y * 16), 1, Color.Parse("#cce8dd"));
        var card = new Rect(-66, -39, 132, 78);
        dc.FillRoundRect(new RoundRect(card.Offset(0, 5).Inflate(5), 12), Color.Parse("#cdeee1"));
        dc.FillRoundRect(new RoundRect(card.Inflate(5), 12), Color.White);
        dc.Save();
        dc.ClipRoundRect(new RoundRect(card, 8));
        dc.FillRect(card, Color.Parse("#c3f2ed"));
        dc.FillCircle(new Point(29, -16), 10, Color.Parse("#ffcc61"));
        dc.FillPath(new PathBuilder().MoveTo(-66, 20).LineTo(-26, -19).QuadTo(new Point(-22, -23), new Point(-18, -19)).LineTo(44, 40).LineTo(-66, 40).Close().ToPath(), Color.Parse("#62d7b0"));
        dc.FillPath(new PathBuilder().MoveTo(-60, 40).LineTo(17, -4).QuadTo(new Point(21, -6), new Point(25, -4)).LineTo(66, 23).LineTo(66, 40).Close().ToPath(), Color.Parse("#11b677"));
        dc.Restore();
        var crop = new Rect(-44, -28, 89, 57);
        var edge = Color.Parse("#007952");
        dc.StrokeRect(crop, edge, new Stroke(1.5f));
        foreach (var p in new[] { crop.TopLeft, crop.TopRight, crop.BottomLeft, crop.BottomRight })
        {
            dc.FillCircle(p, 4, edge); dc.FillCircle(p, 2.5f, Color.White);
        }
        var arrow = new PathBuilder().MoveTo(42, 17).LineTo(70, 29).LineTo(59, 33).LineTo(67, 44).LineTo(60, 49).LineTo(52, 37).LineTo(46, 46).Close().ToPath();
        dc.StrokePath(arrow, Color.White, new Stroke(5, StrokeCap.Round, StrokeJoin.Round));
        dc.FillPath(arrow, Color.Parse("#163d34"));
        dc.Restore();
    }
}
