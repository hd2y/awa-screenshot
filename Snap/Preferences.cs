using AwAUI.Platform;
using Microsoft.Win32;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Snap.Tests")]

namespace Snap;

public sealed record Preferences
{
    public string Shortcut { get; init; } = OperatingSystem.IsMacOS() ? "Ctrl+Cmd+A" : "Alt+A";
    public string DirectoryName { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) is { Length: > 0 } pictures
        ? pictures : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
    public string Pattern { get; init; } = "AwAScreenshot-{date}-{time}-{ms}";
    public bool CloseToTray { get; init; } = true;
    public bool Silent { get; init; } = true;
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string App = "AwAScreenshot";
    static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), App, "settings.txt");

    internal static bool Configured => File.Exists(FileName);
    public static Preferences Read() => ReadFrom(FileName);
    internal static Preferences ReadFrom(string path)
    {
        if (!File.Exists(path)) return new();
        var lines = File.ReadAllLines(path);
        if (lines.Length != 5) throw new InvalidDataException("设置文件不完整");
        return new() { Shortcut = lines[0], DirectoryName = lines[1], Pattern = lines[2],
            CloseToTray = bool.Parse(lines[3]), Silent = bool.Parse(lines[4]) };
    }

    public static bool StartsOnLogin
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return File.Exists(LoginItem.FileName);
            using var key = Registry.CurrentUser.OpenSubKey(Run);
            return key?.GetValue(App) is string { Length: > 0 };
        }
    }

    public void Store(bool? startup = null) => WriteTo(FileName, startup);
    internal void WriteTo(string path, bool? startup = null)
    {
        Name(DateTime.Now);
        if (!Path.IsPathFullyQualified(DirectoryName) || DirectoryName.IndexOfAny(['\n', '\r']) >= 0)
            throw new ArgumentException("保存目录必须为完整路径");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Path.GetRandomFileName();
        try
        {
            File.WriteAllLines(temp, [Shortcut, DirectoryName, Pattern, CloseToTray.ToString(), Silent.ToString()]);
            if (OperatingSystem.IsWindows() && startup.HasValue && startup != StartsOnLogin)
            {
                using var key = Registry.CurrentUser.CreateSubKey(Run);
                var old = key.GetValue(App, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                var kind = old == null ? RegistryValueKind.String : key.GetValueKind(App);
                if (startup.Value) key.SetValue(App, $"\"{Environment.ProcessPath}\" --tray");
                else key.DeleteValue(App, false);
                try { File.Move(temp, path, true); }
                catch
                {
                    if (old == null) key.DeleteValue(App, false);
                    else key.SetValue(App, old, kind);
                    throw;
                }
            }
            else if (!OperatingSystem.IsWindows() && startup.HasValue && startup != StartsOnLogin)
            {
                var entry = startup.Value ? LoginItem.Entry(OperatingSystem.IsMacOS(), Environment.ProcessPath!) : "";
                LoginItem.Commit(LoginItem.FileName, startup.Value, entry, () => File.Move(temp, path, true));
            }
            else File.Move(temp, path, true);
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public static string? Record(PhysicalKey key, KeyModifiers mods)
    {
        if (key is PhysicalKey.ControlLeft or PhysicalKey.ControlRight or PhysicalKey.ShiftLeft or PhysicalKey.ShiftRight
            or PhysicalKey.AltLeft or PhysicalKey.AltRight or PhysicalKey.MetaLeft or PhysicalKey.MetaRight) return null;
        var name = key.ToString();
        if (key is >= PhysicalKey.KeyA and <= PhysicalKey.KeyZ) name = name[3..];
        if (key is >= PhysicalKey.Digit0 and <= PhysicalKey.Digit9) name = name[5..];
        return (mods.HasFlag(KeyModifiers.Control) ? "Ctrl+" : "") +
            (mods.HasFlag(KeyModifiers.Alt) ? "Alt+" : "") +
            (mods.HasFlag(KeyModifiers.Shift) ? "Shift+" : "") +
            (mods.HasFlag(KeyModifiers.Meta) ? OperatingSystem.IsMacOS() ? "Cmd+" : "Win+" : "") + name;
    }

    public string Name(DateTime now)
    {
        if (Pattern.IndexOfAny(['\r','\n']) >= 0) throw new ArgumentException("文件名不能包含换行");
        string stem = Pattern.Replace("{date}", now.ToString("yyyyMMdd"))
            .Replace("{time}", now.ToString("HHmmss")).Replace("{ms}", now.ToString("fff")).Trim();
        if (stem.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) stem = stem[..^4];
        if (stem.Length is 0 or > 180 || stem.EndsWith('.') || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            stem.IndexOfAny(['{','}','/', '\\', ':','*','?','"','<','>','|']) >= 0 ||
            stem.Split('.')[0].ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" ||
            (stem.Length >= 4 && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) && char.IsAsciiDigit(stem[3]) && (stem.Length == 4 || stem[4] == '.')))
            throw new ArgumentException("文件名或占位符无效");
        return stem + ".png";
    }

    public string Save(string name, byte[] bytes)
    {
        Directory.CreateDirectory(DirectoryName);
        for (int i = 0; ; i++)
        {
            var file = i == 0 ? name : $"{Path.GetFileNameWithoutExtension(name)} ({i}).png";
            string path = Path.Combine(DirectoryName, file);
            FileStream output;
            try { output = new(path, FileMode.CreateNew, FileAccess.Write); }
            catch (IOException) when (File.Exists(path) && i < 9999) { continue; }
            using (output) output.Write(bytes);
            return file;
        }
    }

    public GlobalHotKeyGesture Gesture()
    {
        var parts = Shortcut.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries);
        var mods = KeyModifiers.None;
        foreach (var s in parts[..^1])
        {
            var next = s switch
            {
                "ALT" => KeyModifiers.Alt, "SHIFT" => KeyModifiers.Shift, "CTRL" => KeyModifiers.Control,
                "WIN" or "CMD" => KeyModifiers.Meta, _ => throw new ArgumentException("请使用 Ctrl、Alt、Shift 或 Win")
            };
            if ((mods & next) != 0) throw new ArgumentException("修饰键重复");
            mods |= next;
        }
        string key = parts[^1];
        if (key.Length == 1) key = (char.IsAsciiDigit(key[0]) ? "Digit" : "Key") + key;
        if (key.Length == 0 || !char.IsAsciiLetter(key[0]) || !Enum.TryParse<PhysicalKey>(key, true, out var code) || key.Contains(',') ||
            !(code is >= PhysicalKey.F1 and <= PhysicalKey.F11 or PhysicalKey.PrintScreen ||
              mods != 0 && code is >= PhysicalKey.KeyA and <= PhysicalKey.Digit9))
            throw new ArgumentException("请用组合键、F1–F11 或 PrintScreen");
        return new(code, mods);
    }
}
