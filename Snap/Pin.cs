using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace Snap;

public sealed partial class Editor
{
    void Pin()
    {
        if (HostWindow is not { } host) return;
        try { ShowPin(Doc.Export(), longImage == null ? host.Position + frame.TopLeft + Doc.Selection.TopLeft * scale : null, scale); }
        catch (Exception ex) { warning = "无法贴图：" + ex.Message; Refresh(); return; }
        Finished("已贴到桌面 · 拖动移动，右键关闭");
        host.Close();
    }

    internal static void ShowPin(AwAUI.Graphics.Bitmap image, Point? position, float scale)
    {
        try
        {
            if (position == null) scale = Math.Min(1, Math.Min(900f / image.Width, 650f / image.Height));
            var pin = new Window(new WindowOptions
            {
                Title = "贴图 · 右键关闭",
                Decorations = WindowDecorations.None,
                Size = new Size(image.Width * scale, image.Height * scale),
                Position = position,
                StartupLocation = position == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.Manual,
                ShowInTaskbar = false,
                Topmost = true,
                Resizable = false
            });
            var preview = new DrawingSurface(ctx => ctx.DrawingContext.DrawImage(image, ctx.ContentBox))
            {
                Width = image.Width * scale,
                Height = image.Height * scale,
                Style = "width:100%; height:100%; cursor:move;",
                OnWheel = e =>
                {
                    scale = Math.Clamp(scale * (e.DeltaY > 0 ? 1.12f : 1 / 1.12f), .02f, 5);
                    pin.Resize(new Size(Math.Max(1, image.Width * scale), Math.Max(1, image.Height * scale)));
                },
                OnPointerDown = e =>
                {
                    if (e.Button == PointerButtons.Right) pin.Close();
                    else if (e.Button == PointerButtons.Left) pin.BeginDragMove();
                }
            };
            pin.Content = new Div
            {
                Style = "display:flex; width:100%; height:100%; overflow:hidden;",
                Children = [preview]
            };
            pin.Closed += _ => image.Dispose();
            pin.Show();
        }
        catch { image.Dispose(); throw; }
    }
}
