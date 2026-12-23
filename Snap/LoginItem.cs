using System.Security;

namespace Snap;

// Per-user login entries; never modify the system launchd or XDG directories.
internal static class LoginItem
{
    internal static string Location(bool mac, string home, string? config) => mac
        ? Path.Combine(home, "Library", "LaunchAgents", "com.github.hd2y.awa-screenshot.plist")
        : Path.Combine(config != null && Path.IsPathFullyQualified(config) ? config : Path.Combine(home, ".config"),
            "autostart", "awa-screenshot.desktop");

    internal static string FileName => Location(OperatingSystem.IsMacOS(),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"));

    internal static string Entry(bool mac, string exe)
    {
        if (!Path.IsPathFullyQualified(exe) || exe.Any(char.IsControl) || Path.GetFileNameWithoutExtension(exe) == "dotnet")
            throw new ArgumentException("请从已安装的轻截图程序设置登录启动");
        if (mac) return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0"><dict>
              <key>Label</key><string>com.github.hd2y.awa-screenshot</string>
              <key>ProgramArguments</key><array><string>{SecurityElement.Escape(exe)}</string><string>--tray</string></array>
              <key>LimitLoadToSessionType</key><string>Aqua</string>
              <key>RunAtLoad</key><true/>
            </dict></plist>
            """;
        // Exec quoting is parsed after Desktop Entry string escapes; % introduces a field code.
        var quoted = exe.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("$", "\\$").Replace("`", "\\`")
            .Replace("\\", "\\\\").Replace("%", "%%");
        return $"""
            [Desktop Entry]
            Type=Application
            Name=AwAScreenshot
            Exec="{quoted}" --tray
            Terminal=false
            """;
    }

    internal static void Commit(string path, bool enable, string entry, Action save)
    {
        var old = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (enable) Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Path.GetRandomFileName();
        try
        {
            if (enable) { File.WriteAllText(temp, entry); File.Move(temp, path, true); }
            else File.Delete(path);
            try { save(); }
            catch
            {
                if (old == null) File.Delete(path);
                else { File.WriteAllBytes(temp, old); File.Move(temp, path, true); }
                throw;
            }
        }
        finally { File.Delete(temp); }
    }
}
