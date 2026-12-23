using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;

SnapApp.StartupArgs = args;
return AwAppBuilder.Create()
    .UseSingleInstance("hd2y.AwAScreenshot", activation => SnapApp.Home?.Dispatch(activation.Arguments), activateMainWindow: false)
    .UseShutdownMode(ShutdownMode.OnMainWindowClose)
#if DEBUG
    .UseDevToolsPanel()
#endif
    .Run<SnapApp>(args);

sealed class SnapApp : Application
{
    public static string[] StartupArgs = [];
    public static Snap.Launcher? Home;
    static readonly AwAUI.Graphics.Bitmap Logo = LoadLogo();
    static AwAUI.Graphics.Bitmap LoadLogo()
    {
        using var stream = typeof(SnapApp).Assembly.GetManifestResourceStream("snap.png")!;
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return AwAUI.Imaging.PngCodec.Decode(data.ToArray());
    }
    protected override Node CreateMainView() => Home = new Snap.Launcher
    {
        Capture = ScreenCapture.Grab, ClipboardFallback = WaylandClipboard.Copy,
        PasteFallback = WaylandClipboard.Read, Logo = Logo,
        PresentPanel = OperatingSystem.IsMacOS() ? MacOverlay.Present : null,
        Arguments = StartupArgs,
        VersionName = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(
            typeof(SnapApp).Assembly)!.InformationalVersion.Split('+')[0]
    };
    protected override void ConfigureMainWindow(WindowOptions options)
    {
        if (OperatingSystem.IsMacOS()) MacReopen.Install();
        options.Title = "轻截图 · AwAScreenshot";
        options.Size = new Size(470, 540);
        options.Icon = Logo;
        options.Resizable = false;
        options.StartupLocation = WindowStartupLocation.CenterScreen;
    }
}
