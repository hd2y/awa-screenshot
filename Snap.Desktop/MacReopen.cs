using System.Runtime.InteropServices;

// Clicking a running .app in Finder or the Dock does not start another process.
// Add the optional reopen callback to AwAUI's existing delegate, preserving its other handlers.
internal static unsafe partial class MacReopen
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";

    internal static void Install()
    {
        var app = Send(GetClass("NSApplication"), Selector("sharedApplication"));
        var target = Send(app, Selector("delegate"));
        if (target == 0) return;
        var cls = ObjectClass(target);
        if (cls != GetClass("AwAUIAppDelegate")) return;
        AddMethod(cls, Selector("applicationShouldHandleReopen:hasVisibleWindows:"), &Reopen, "B@:@B");
    }

    [UnmanagedCallersOnly]
    static byte Reopen(nint self, nint selector, nint app, byte visible)
    {
        try { SnapApp.Home?.Reveal(); }
        catch { return 1; }
        return 0;
    }

    [LibraryImport(ObjC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetClass(string name);
    [LibraryImport(ObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Selector(string name);
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial nint Send(nint target, nint selector);
    [LibraryImport(ObjC, EntryPoint = "object_getClass")]
    private static partial nint ObjectClass(nint target);
    [LibraryImport(ObjC, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte AddMethod(nint cls, nint selector, delegate* unmanaged<nint, nint, nint, byte, byte> callback, string encoding);
}
