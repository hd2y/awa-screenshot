using System.Runtime.InteropServices;

namespace Snap;

// Keep the Windows NativeAOT binary small by using the OS HTTPS stack.
internal static class WindowsReleases
{
    public static byte[] Download()
    {
        const string path = "/repos/hd2y/awa-screenshot/releases";
        nint session = 0, connection = 0, request = 0;
        try
        {
            session = WinHttpOpen("AwAScreenshot", 4, null, null, 0);
            if (session == 0 || !WinHttpSetTimeouts(session, 5000, 5000, 8000, 8000)) throw new IOException();
            connection = WinHttpConnect(session, "api.github.com", 443, 0);
            if (connection == 0) throw new IOException();
            request = WinHttpOpenRequest(connection, "GET", path, null, null, 0, 0x00800000);
            uint length = sizeof(uint);
            if (request == 0 || !WinHttpSendRequest(request, null, 0, 0, 0, 0, 0) ||
                !WinHttpReceiveResponse(request, 0) ||
                !WinHttpQueryHeaders(request, 0x20000013, null, out uint status, ref length, 0) ||
                status != 200) throw new IOException();
            using var output = new MemoryStream();
            var buffer = new byte[16384];
            while (WinHttpReadData(request, buffer, buffer.Length, out int count))
            {
                if (count == 0) return output.ToArray();
                if (output.Length + count > 4_000_000) break;
                output.Write(buffer, 0, count);
            }
            throw new IOException();
        }
        finally
        {
            if (request != 0) WinHttpCloseHandle(request);
            if (connection != 0) WinHttpCloseHandle(connection);
            if (session != 0) WinHttpCloseHandle(session);
        }
    }

    const string Lib = "winhttp.dll";
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern nint WinHttpOpen(string agent, uint type, string? proxy, string? bypass, uint flags);
    [DllImport(Lib)] static extern bool WinHttpSetTimeouts(nint session, int resolve, int connect, int send, int receive);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern nint WinHttpConnect(nint session, string host, ushort port, uint reserved);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern nint WinHttpOpenRequest(nint connection, string verb, string path, string? version, string? referer, nint types, uint flags);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern bool WinHttpSendRequest(nint request, string? headers, uint length, nint data, uint size, uint total, nuint context);
    [DllImport(Lib)] static extern bool WinHttpReceiveResponse(nint request, nint reserved);
    [DllImport(Lib, CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern bool WinHttpQueryHeaders(nint request, uint query, string? name, out uint status, ref uint size, nint index);
    [DllImport(Lib)] static extern bool WinHttpReadData(nint request, [Out] byte[] bytes, int length, out int count);
    [DllImport(Lib)] static extern bool WinHttpCloseHandle(nint handle);
}
