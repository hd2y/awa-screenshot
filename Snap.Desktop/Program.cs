using AwAUI;
using AwAUI.Desktop;
using AwAUI.Platform;
using AwAUI.UI;

return AwAppBuilder.Create()
#if DEBUG
    .UseDevToolsPanel()
#endif
    .Run<SnapApp>(args);

sealed class SnapApp : Application
{
    protected override Node CreateMainView() => new Snap.Launcher { Capture = ScreenCapture.Grab, ClipboardFallback = WaylandClipboard.Copy };
    protected override void ConfigureMainWindow(WindowOptions options)
    {
        options.Title = "轻截图 · AwAScreenshot";
        options.Size = new Size(410, 398);
        options.Resizable = false;
        options.StartupLocation = WindowStartupLocation.CenterScreen;
    }
}
