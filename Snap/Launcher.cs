using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;

namespace Snap;

public sealed partial class Launcher : Component
{
    public Func<Bitmap> Capture { get; set; } = null!;
    public Func<Bitmap, Task<bool>>? ClipboardFallback { get; set; }
    readonly State<string> status = new("拖动框选，双击选区复制");
    readonly State<int> delay = new(0);
    readonly State<bool> registered = new(false);
    GlobalHotKeyRegistration? shortcut;
    bool capturing;

    protected override void OnMount()
    {
        if (!Platform.HotKeys.IsSupported) return;
        try
        {
            shortcut = Platform.HotKeys.Register(new GlobalHotKeyGesture(PhysicalKey.KeyA,
                OperatingSystem.IsMacOS() ? KeyModifiers.Meta | KeyModifiers.Control : KeyModifiers.Alt), Start);
            registered.Value = shortcut != null;
        }
        catch (InvalidOperationException) { registered.Value = false; }
    }
    protected override void OnUnmount() => shortcut?.Dispose();

    async void Start()
    {
        var home = HostWindow;
        if (capturing || home == null) return;
        var ui = new UIThread(home.Host!.Dispatcher!);
        capturing = true;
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
                State = WindowState.FullScreen,
                Topmost = true,
                ShowInTaskbar = false
            })
            {
                Content = new Editor { ClipboardFallback = ClipboardFallback, Doc = new Document(image), Finished = message => status.Value = message }
            };
            overlay.Closed += _ => done.TrySetResult();
            overlay.Show();
            await done.Task;
        }
        catch (Exception ex) { await ui; status.Value = "截图失败：" + ex.Message; }
        finally
        {
            await ui;
            capturing = false;
            if (!home.IsClosed) home.BringToFront();
        }
    }

    protected override string GlobalStyleSheet => """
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

    protected override Node Build() => new Div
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
                  new Text(OperatingSystem.IsMacOS() ? "⌃ ⌘ A" : "Alt + A") { Class = "key" } : new Text("")] }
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
