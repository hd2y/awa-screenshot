using System.Runtime.InteropServices;
using AwAUI.UI;

// A capture panel must join the current Space, not ask AppKit to create a new
// fullscreen desktop or activate the launcher's Space behind the frontmost app.
internal static unsafe partial class MacOverlay
{
    const string ObjC = "/usr/lib/libobjc.A.dylib";
    const long AllSpaces = 1, IgnoreCycle = 1 << 6, FullScreenAuxiliary = 1 << 8, AllApplications = 1 << 18;
    static nint keyPanel;

    internal static void Present(Window window, bool keyboard)
    {
        if (window.TryGetPlatformHandle() is not { HandleDescriptor: "NSWindow", Handle: var panel } || panel == 0) return;
        // CanActivate=false creates AwAUI's non-activating NSPanel. Only the editor
        // should accept keys; leave the progress strip and all other panels alone.
        if (keyboard && ObjectClass(panel) == GetClass("AwAUINonActivatingPanel"))
        {
            if (keyPanel == 0)
            {
                var cls = Allocate(ObjectClass(panel), "AwAScreenshotKeyPanel", 0);
                if (cls == 0) throw new InvalidOperationException("无法创建截图面板");
                AddMethod(cls, Selector("canBecomeKeyWindow"), &CanBecomeKey, "c@:");
                Register(cls);
                keyPanel = cls;
            }
            SetClass(panel, keyPanel);
        }
        long behavior = AllSpaces | IgnoreCycle | FullScreenAuxiliary;
        if (OperatingSystem.IsMacOSVersionAtLeast(13)) behavior |= AllApplications;
        Set(panel, Selector("setCollectionBehavior:"), behavior);
        Set(panel, Selector("setLevel:"), WindowLevel(8) + 1); // above status bar, below system alerts
        Send(panel, Selector("orderFrontRegardless"));
        if (keyboard) Send(panel, Selector("makeKeyWindow"));
    }

    [UnmanagedCallersOnly]
    static byte CanBecomeKey(nint self, nint cmd) => 1;

    [LibraryImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics", EntryPoint = "CGWindowLevelForKey")]
    private static partial int WindowLevel(int key);
    [LibraryImport(ObjC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint GetClass(string name);
    [LibraryImport(ObjC, EntryPoint = "object_getClass")]
    private static partial nint ObjectClass(nint obj);
    [LibraryImport(ObjC, EntryPoint = "object_setClass")]
    private static partial nint SetClass(nint obj, nint cls);
    [LibraryImport(ObjC, EntryPoint = "objc_allocateClassPair", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Allocate(nint parent, string name, nuint extra);
    [LibraryImport(ObjC, EntryPoint = "objc_registerClassPair")]
    private static partial void Register(nint cls);
    [LibraryImport(ObjC, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8)]
    private static partial byte AddMethod(nint cls, nint selector, delegate* unmanaged<nint, nint, byte> callback, string encoding);
    [LibraryImport(ObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint Selector(string name);
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Set(nint obj, nint selector, long value);
    [LibraryImport(ObjC, EntryPoint = "objc_msgSend")]
    private static partial void Send(nint obj, nint selector);
}
