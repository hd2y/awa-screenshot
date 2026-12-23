using AwAUI;
using AwAUI.Platform;
using AwAUI.UI;

namespace Snap;

public sealed partial class Launcher
{
    readonly State<bool> settings = new(false);
    readonly State<string> feedback = new("");
    readonly State<string> update = new("");
    readonly State<int> revision = new(0);
    readonly State<bool> recording = new(false);
    readonly Ref<Element> recorder = new();
    bool startup;
    string? pattern, directory;

    void OpenSettings()
    {
        recording.Value = false;
        pattern = directory = null;
        feedback.Value = "";
        try { startup = Preferences.StartsOnLogin; }
        catch { feedback.Value = "无法读取自启动状态"; }
        settings.Value = true;
        revision.Value++;
        Reveal();
    }

    void LeaveSettings()
    {
        recording.Value = false;
        if (CommitField(true) && CommitField(false)) settings.Value = false;
    }

    static Button Small(string name, Action click) => new(name) { Class = "small", OnClick = _ => click() };
    static Div Row(params Node[] nodes) => new() { Class = "row", Children = [..nodes] };
    static Text Caption(string label) => new(label) { Class = "caption" };

    void RecordKey(KeyEvent e)
    {
        if (!recording.Peek()) return;
        e.PreventDefault();
        e.StopPropagation();
        if (e.PhysicalKey == PhysicalKey.Escape) { recording.Value = false; return; }
        var value = Preferences.Record(e.PhysicalKey, e.Modifiers);
        if (value != null) Apply(prefs with { Shortcut = value }, checkKey: true);
    }

    bool CommitField(bool folder)
    {
        var value = folder ? directory : pattern;
        if (folder) directory = null;
        else pattern = null;
        if (value == null) return true;
        var next = folder ? prefs with { DirectoryName = value.Trim() } : prefs with { Pattern = value };
        return next == prefs || Apply(next);
    }

    Input Field(bool folder, int version) => new()
    {
        Class = "field", Key = $"{folder}-{version}",
        Value = folder ? directory ?? prefs.DirectoryName : pattern ?? prefs.Pattern,
        OnInput = e => { if (folder) directory = e.Value; else pattern = e.Value; },
        OnBlur = _ => CommitField(folder),
        OnKeyDown = e =>
        {
            if (e.IsComposing) return;
            if (e.PhysicalKey == PhysicalKey.Enter) { e.PreventDefault(); CommitField(folder); }
            if (e.PhysicalKey == PhysicalKey.Escape)
            {
                if (folder) directory = null;
                else pattern = null;
                revision.Value++;
            }
        }
    };

    Node Settings()
    {
        int version = revision.Value;
        bool active = recording.Value;
        var closeLabel = !hasTray ? "关闭时最小化" : OperatingSystem.IsMacOS() ? "关闭到菜单栏" : "关闭到托盘";
        return new Div { Class = "config", Children =
        [
            new Text("设置") { Style = "font-size:22px; font-weight:700; color:#182a26;" },
            Caption("全局截图快捷键   ·   点击录制或选用预设"),
            new Button(active ? "请按组合键，Esc 取消" : prefs.Shortcut + "    ·    录制快捷键")
            {
                Class = "field", Ref = recorder, TabIndex = 0,
                Style = active ? "background:#e5f8ef; border-color:#08a967; cursor:pointer;" : "cursor:pointer;",
                OnClick = _ => { feedback.Value = ""; recording.Value = !recording.Peek(); recorder.Current?.Focus(); },
                OnKeyDown = RecordKey, OnBlur = _ => recording.Value = false
            },
            Row(OperatingSystem.IsMacOS() ? Small("⌃⌘A  默认", () => Apply(prefs with { Shortcut = "Ctrl+Cmd+A" }, checkKey: true))
                : Small("微信  Alt+A", () => Apply(prefs with { Shortcut = "Alt+A" }, checkKey: true)),
                Small("QQ  Ctrl+Alt+A", () => Apply(prefs with { Shortcut = "Ctrl+Alt+A" }, checkKey: true)),
                Small("Snipaste  F1", () => Apply(prefs with { Shortcut = "F1" }, checkKey: true))),
            Row(Caption(OperatingSystem.IsMacOS() ? "快速保存目录   ·   Cmd+Shift+S" : "快速保存目录   ·   Ctrl+Shift+S"), Small("浏览…", Browse)),
            Field(true, version),
            Caption("PNG 文件名   ·   {date} 日期   {time} 时间   {ms} 毫秒"),
            Field(false, version),
            Row(
                Small(startup ? "登录启动 ✓" : "登录启动 关", () => Apply(prefs, !startup)),
                Small(prefs.Silent ? "静默启动 ✓" : "静默启动 关", () => Apply(prefs with { Silent = !prefs.Silent })),
                Small(prefs.CloseToTray ? closeLabel : "关闭时退出", () => Apply(prefs with { CloseToTray = !prefs.CloseToTray }))),
            new Text(feedback.Value.Length == 0 ? "更改自动生效，文本在回车或移开焦点后应用" : feedback.Value)
                { Style = "font-size:13px; height:42px; color:#976136;" },
            Row(Small("恢复默认", () => Apply(new(), false, true)), Small("返回", LeaveSettings), Small("退出程序", Quit))
        ] };
    }

    async void Browse()
    {
        var ui = new UIThread(HostWindow!.Host!.Dispatcher!);
        try
        {
            var result = await Platform.Files.PickFolderAsync(new FilePickerOptions { Title = "快速保存目录" });
            await ui;
            if (result.IsOk && result.Value?.Path is { } path) Apply(prefs with { DirectoryName = path });
            else if (result.Status != PickerStatus.Cancelled) feedback.Value = "无法打开目录选择器";
        }
        catch (Exception ex) { await ui; feedback.Value = ex.Message; }
    }

    bool Apply(Preferences next, bool? login = null, bool checkKey = false)
    {
        recording.Value = false;
        GlobalHotKeyRegistration? replacement = null;
        try
        {
            next.Name(DateTime.Now);
            if (next.DirectoryName != prefs.DirectoryName)
            {
                if (!Path.IsPathFullyQualified(next.DirectoryName)) throw new ArgumentException("请选择完整的保存路径");
                Directory.CreateDirectory(next.DirectoryName);
                using var probe = new FileStream(Path.Combine(next.DirectoryName, Path.GetRandomFileName()),
                    FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            if (checkKey && (shortcut == null || next.Gesture() != prefs.Gesture()))
            {
                if (shortcut == null) next.Gesture();
                if (!Platform.HotKeys.IsSupported) throw new ArgumentException("当前桌面不支持全局快捷键");
                try { replacement = Register(next); }
                catch { throw new ArgumentException($"{next.Shortcut} 已被占用或系统不支持，请换一个组合键"); }
            }
            next.Store(login);
        }
        catch (Exception ex)
        {
            replacement?.Dispose();
            string reason = ex switch
            {
                UnauthorizedAccessException => "没有写入权限",
                IOException => "无法写入，请检查路径、磁盘空间和文件占用",
                _ => ex.Message
            };
            status.Value = feedback.Value = "未应用，已保留原设置 · " + reason;
            revision.Value++;
            return false;
        }

        if (replacement != null)
        {
            shortcut?.Dispose();
            shortcut = replacement;
            registered.Value = true;
        }
        prefs = next;
        startup = login ?? startup;
        feedback.Value = "已应用";
        status.Value = registered.Peek() ? "拖动框选，双击选区复制" : "快捷键不可用，请在设置中更换";
        if (tray != null && registered.Peek()) tray.ToolTip = TrayHint;
        revision.Value++;
        return true;
    }

    bool checking;
    Uri? release;
    async void CheckUpdate()
    {
        if (checking) return;
        var ui = new UIThread(HostWindow!.Host!.Dispatcher!);
        checking = true;
        try
        {
            if (release != null)
            {
                if (!await Platform.Launcher.LaunchUriAsync(release)) throw new IOException();
                return;
            }
            update.Value = "正在查询 GitHub Releases…";
            var tag = await Releases.Latest(VersionName);
            await ui;
            if (tag == null) update.Value = "未发现更新版本";
            else
            {
                release = new Uri("https://github.com/hd2y/awa-screenshot/releases/tag/" + Uri.EscapeDataString(tag));
                update.Value = $"发现 {tag}，再次点击打开发布页下载安装";
            }
        }
        catch { await ui; update.Value = "检查更新失败，请检查网络后重试"; }
        finally { await ui; checking = false; }
    }
}
