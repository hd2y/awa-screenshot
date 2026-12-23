using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace Snap;

public sealed partial class Editor
{
    void Pin()
    {
        if (HostWindow is not { } host) return;
        var image = Doc.Export();
        try
        {
            var pin = new Window(new WindowOptions
            {
                Title = "贴图 · 右键关闭",
                Decorations = WindowDecorations.None,
                Size = new Size(image.Width * scale, image.Height * scale),
                Position = host.Position + frame.TopLeft + Doc.Selection.TopLeft * scale,
                Topmost = true,
                Resizable = false
            });
            var preview = new DrawingSurface(ctx => ctx.DrawingContext.DrawImage(image, ctx.ContentBox))
            {
                Width = image.Width * scale,
                Height = image.Height * scale,
                Style = "width:100%; height:100%; cursor:move;",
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
        catch (Exception ex)
        {
            image.Dispose();
            warning = "无法贴图：" + ex.Message;
            Refresh();
            return;
        }
        Finished("已贴到桌面 · 拖动移动，右键关闭");
        host.Close();
    }
}
