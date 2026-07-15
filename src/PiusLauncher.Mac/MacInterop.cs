using System;
using System.Runtime.InteropServices;

namespace PiusLauncher;

// Thin Objective-C runtime bridge for the AppKit facilities the launcher needs on macOS:
// the global mouse location, the frame of our NSStatusItem's menu-bar window (for hover
// detection - AppKit exposes no hover event for status items, so we poll exactly like the
// Windows build polls the tray area), file icons via NSWorkspace, and app activation.
public static class MacInterop
{
	[StructLayout(LayoutKind.Sequential)]
	public struct NSPoint
	{
		public double X;
		public double Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct NSSize
	{
		public double Width;
		public double Height;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct NSRect
	{
		public NSPoint Origin;
		public NSSize Size;
	}

	private const string LibObjC = "/usr/lib/libobjc.A.dylib";

	[DllImport(LibObjC, EntryPoint = "objc_getClass")]
	private static extern nint GetClass(string name);

	[DllImport(LibObjC, EntryPoint = "sel_registerName")]
	private static extern nint GetSelector(string name);

	[DllImport(LibObjC, EntryPoint = "object_getClassName")]
	private static extern nint GetClassNamePtr(nint obj);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendId(nint receiver, nint selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdId(nint receiver, nint selector, nint arg);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdIdId(nint receiver, nint selector, nint arg1, nint arg2);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdIdIdId(nint receiver, nint selector, nint arg1, nint arg2, nint arg3);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdNUInt(nint receiver, nint selector, nuint arg);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdLong(nint receiver, nint selector, long arg);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nuint SendNUInt(nint receiver, nint selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern bool SendBoolLong(nint receiver, nint selector, long arg);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern void SendVoidBool(nint receiver, nint selector, bool arg);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdString(nint receiver, nint selector, string utf8);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern NSPoint SendPoint(nint receiver, nint selector);

	// Structs larger than 16 bytes are returned by-register on arm64 (plain objc_msgSend)
	// but through a hidden pointer on x86_64 (objc_msgSend_stret).
	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern NSRect SendRectArm64(nint receiver, nint selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend_stret")]
	private static extern void SendRectX64(out NSRect result, nint receiver, nint selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern nint SendIdRectRef(nint receiver, nint selector, ref NSRect rect, nint context, nint hints);

	[DllImport("/usr/lib/libSystem.dylib", EntryPoint = "dlopen")]
	private static extern nint DlOpen(string path, int mode);

	private static readonly bool IsArm64 = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

	static MacInterop()
	{
		DlOpen("/System/Library/Frameworks/AppKit.framework/AppKit", 2);
	}

	private static NSRect SendRect(nint receiver, nint selector)
	{
		if (IsArm64)
		{
			return SendRectArm64(receiver, selector);
		}
		SendRectX64(out NSRect result, receiver, selector);
		return result;
	}

	private static nint SharedApplication()
	{
		return SendId(GetClass("NSApplication"), GetSelector("sharedApplication"));
	}

	private static nint CreateNSString(string value)
	{
		return SendIdString(GetClass("NSString"), GetSelector("stringWithUTF8String:"), value);
	}

	public static void SetActivationPolicyAccessory()
	{
		try
		{
			SendBoolLong(SharedApplication(), GetSelector("setActivationPolicy:"), 1L);
		}
		catch
		{
		}
	}

	public static void ActivateIgnoringOtherApps()
	{
		try
		{
			SendVoidBool(SharedApplication(), GetSelector("activateIgnoringOtherApps:"), arg: true);
		}
		catch
		{
		}
	}

	// Global pointer location in AppKit screen coordinates (points, origin bottom-left).
	public static NSPoint GetMouseLocation()
	{
		return SendPoint(GetClass("NSEvent"), GetSelector("mouseLocation"));
	}

	// Frame (points) of the primary screen (the one carrying the menu bar).
	public static NSRect GetPrimaryScreenFrame()
	{
		nint screens = SendId(GetClass("NSScreen"), GetSelector("screens"));
		if (screens == 0 || SendNUInt(screens, GetSelector("count")) == 0)
		{
			return default(NSRect);
		}
		nint screen = SendIdNUInt(screens, GetSelector("objectAtIndex:"), 0u);
		return screen == 0 ? default(NSRect) : SendRect(screen, GetSelector("frame"));
	}

	// Frame (AppKit screen coordinates, points) of this process's menu-bar status item.
	// The status item Avalonia creates for the TrayIcon lives in an NSStatusBarWindow owned
	// by this process, so it shows up in [NSApp windows].
	public static bool TryGetStatusItemFrame(out NSRect frame)
	{
		frame = default(NSRect);
		try
		{
			nint windows = SendId(SharedApplication(), GetSelector("windows"));
			if (windows == 0)
			{
				return false;
			}
			nuint count = SendNUInt(windows, GetSelector("count"));
			for (nuint i = 0; i < count; i++)
			{
				nint window = SendIdNUInt(windows, GetSelector("objectAtIndex:"), i);
				if (window == 0)
				{
					continue;
				}
				string className = Marshal.PtrToStringAnsi(GetClassNamePtr(window)) ?? string.Empty;
				if (className.Contains("StatusBarWindow", StringComparison.Ordinal))
				{
					frame = SendRect(window, GetSelector("frame"));
					return frame.Size.Width > 0.0 && frame.Size.Height > 0.0;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	// PNG bytes of the Finder icon for a path (files, folders, and .app bundles), rendered
	// at up to 128x128. Returns null when no icon can be produced.
	public static byte[] GetFileIconPng(string path)
	{
		try
		{
			nint workspace = SendId(GetClass("NSWorkspace"), GetSelector("sharedWorkspace"));
			if (workspace == 0)
			{
				return null;
			}
			nint image = SendIdId(workspace, GetSelector("iconForFile:"), CreateNSString(path));
			return NSImageToPng(image);
		}
		catch
		{
			return null;
		}
	}

	// PNG bytes of the generic icon associated with a file extension such as "html", used
	// for website targets where no local file exists.
	public static byte[] GetFileTypeIconPng(string extension)
	{
		try
		{
			nint workspace = SendId(GetClass("NSWorkspace"), GetSelector("sharedWorkspace"));
			if (workspace == 0)
			{
				return null;
			}
			nint image = SendIdId(workspace, GetSelector("iconForFileType:"), CreateNSString(extension));
			return NSImageToPng(image);
		}
		catch
		{
			return null;
		}
	}

	private static byte[] NSImageToPng(nint image)
	{
		if (image == 0)
		{
			return null;
		}
		NSRect proposed = new NSRect
		{
			Origin = default(NSPoint),
			Size = new NSSize
			{
				Width = 128.0,
				Height = 128.0
			}
		};
		nint cgImage = SendIdRectRef(image, GetSelector("CGImageForProposedRect:context:hints:"), ref proposed, 0, 0);
		if (cgImage == 0)
		{
			return null;
		}
		nint rep = SendIdId(SendId(GetClass("NSBitmapImageRep"), GetSelector("alloc")), GetSelector("initWithCGImage:"), cgImage);
		if (rep == 0)
		{
			return null;
		}
		try
		{
			// 4 == NSBitmapImageFileTypePNG
			nint data = SendIdIdId(rep, GetSelector("representationUsingType:properties:"), 4, 0);
			if (data == 0)
			{
				return null;
			}
			nuint length = SendNUInt(data, GetSelector("length"));
			nint bytes = SendId(data, GetSelector("bytes"));
			if (length == 0 || bytes == 0)
			{
				return null;
			}
			byte[] managed = new byte[length];
			Marshal.Copy(bytes, managed, 0, (int)length);
			return managed;
		}
		finally
		{
			SendId(rep, GetSelector("release"));
		}
	}
}
