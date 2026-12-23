using System.Text.Json;
using System.Diagnostics;

namespace Snap;

public static class Releases
{
    public static bool Newer(string tag, string current)
    {
        var a = tag.TrimStart('v').Split('-', 2);
        var b = current.TrimStart('v').Split('-', 2);
        if (!Version.TryParse(a[0], out var next) || !Version.TryParse(b[0], out var local) ||
            next.Build < 0 || next.Revision >= 0 || (a.Length > b.Length)) return false;
        if (next != local) return next > local;
        if (a.Length != b.Length) return a.Length < b.Length;
        if (a.Length == 1) return false;
        var left = a[1].Split('.');
        var right = b[1].Split('.');
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            bool x = int.TryParse(left[i], out int l), y = int.TryParse(right[i], out int r);
            int diff = x && y ? l.CompareTo(r) : x != y ? (x ? -1 : 1) : string.CompareOrdinal(left[i], right[i]);
            if (diff != 0) return diff > 0;
        }
        return left.Length > right.Length;
    }

    // Reuse the system HTTPS client on Unix. Disable user curl configuration.
    static async Task<byte[]> Download(bool latestPage = false)
    {
        var info = new ProcessStartInfo("/usr/bin/curl")
        {
            UseShellExecute = false, RedirectStandardOutput = true,
            ArgumentList = { "-q", "-fsS", "--max-time", "12", "--max-filesize", "4000000",
                "-A", "AwAScreenshot" }
        };
        if (latestPage)
        {
            // Inspect the redirect without following it or downloading the release page.
            foreach (var arg in new[] { "-I", "-o", "/dev/null", "-w", "%{redirect_url}",
                "https://github.com/hd2y/awa-screenshot/releases/latest" }) info.ArgumentList.Add(arg);
        }
        else info.ArgumentList.Add("https://api.github.com/repos/hd2y/awa-screenshot/releases");
        using var process = Process.Start(info) ?? throw new IOException();
        using var data = new MemoryStream();
        var block = new byte[16384];
        int n;
        while ((n = await process.StandardOutput.BaseStream.ReadAsync(block)) > 0)
        {
            if (data.Length + n > 4_000_000) { process.Kill(); throw new IOException(); }
            data.Write(block, 0, n);
        }
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException();
        return data.ToArray();
    }

    public static async Task<string?> Latest(string current)
    {
        byte[] bytes;
        try { bytes = OperatingSystem.IsWindows() ? await Task.Run(WindowsReleases.Download) : await Download(); }
        catch (IOException) when (!OperatingSystem.IsWindows() && !current.Contains('-'))
        {
            // Shared networks often exhaust GitHub's anonymous API quota.
            const string prefix = "https://github.com/hd2y/awa-screenshot/releases/tag/";
            var url = System.Text.Encoding.UTF8.GetString(await Download(latestPage: true));
            if (!url.StartsWith(prefix, StringComparison.Ordinal)) throw;
            var stable = url[prefix.Length..];
            if (!Newer(stable, "0.0.0")) throw;
            return Newer(stable, current) ? stable : null;
        }
        using var data = JsonDocument.Parse(bytes);
        string? best = null;
        foreach (var item in data.RootElement.EnumerateArray())
        {
            if (item.GetProperty("draft").GetBoolean() ||
                (item.GetProperty("prerelease").GetBoolean() && !current.Contains('-'))) continue;
            if (item.GetProperty("tag_name").GetString() is { } tag && Newer(tag, current) &&
                (best == null || Newer(tag, best) || Newer(tag.Split('-')[0], best.Split('-')[0]))) best = tag;
        }
        return best;
    }
}
