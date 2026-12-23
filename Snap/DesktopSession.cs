using System.Diagnostics;

namespace Snap;

internal static class DesktopSession
{
    // A Linux tray provider can successfully create an invisible icon even without a panel.
    internal static bool HasTrayHost()
    {
        if (!OperatingSystem.IsLinux()) return true;
        try
        {
            using var probe = Process.Start(new ProcessStartInfo("dbus-send")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                ArgumentList = { "--session", "--print-reply", "--reply-timeout=700", "--dest=org.kde.StatusNotifierWatcher",
                    "/StatusNotifierWatcher", "org.freedesktop.DBus.Properties.Get", "string:org.kde.StatusNotifierWatcher",
                    "string:IsStatusNotifierHostRegistered" }
            })!;
            if (!probe.WaitForExit(1000)) { probe.Kill(); return false; }
            return probe.ExitCode == 0 && probe.StandardOutput.ReadToEnd().Contains("boolean true");
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    internal static bool StartHidden(bool show, bool tray, bool silent, bool configured, bool error) =>
        !show && !error && (tray || (silent && configured));
}
