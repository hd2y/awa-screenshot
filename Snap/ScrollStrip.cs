using AwAUI;
using AwAUI.UI;

namespace Snap;

// Keep every pixel of the controls (including their shadow) outside the crop.
internal sealed class ScrollStrip : Component
{
    internal readonly State<string> Message = new("请缓慢向下滚动");
    internal required Action<bool> Stop { get; init; }

    internal static Rect? Place(Rect work, Rect area)
    {
        const int width = 324, height = 48;
        work = work.Inflate(-12);
        if (work.Width < width || work.Height < height) return null;
        foreach (float y in new[] { work.Top, work.Bottom - height })
        foreach (float x in new[] { work.Center.X - width / 2, work.Right - width, work.Left })
        {
            var slot = new Rect(x, y, width, height);
            if (!slot.Intersects(area.Inflate(24))) return slot;
        }
        return null;
    }

    protected override Node Build() => new Div
    {
        Style = "display:flex;flex-direction:row;align-items:center;gap:8px;padding:8px;width:100%;height:100%;background:#162522;",
        Children = [
            new Text(Message.Value) { Style = "flex:1;color:white;font-size:13px;" },
            new Button("取消") { Style = "width:52px;height:32px;background:#374c48;color:white;border-radius:5px;", OnClick = _ => Stop(true) },
            new Button("完成") { Style = "width:58px;height:32px;background:#07875c;color:white;border-radius:5px;", OnClick = _ => Stop(false) }
        ]
    };
}
