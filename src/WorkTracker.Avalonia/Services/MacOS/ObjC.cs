using System.Runtime.InteropServices;

namespace WorkTracker.Avalonia.Services.MacOS;

/// <summary>
/// The parts of the Objective-C runtime the app calls into directly.
/// <para>
/// <c>objc_msgSend</c> has to be bound once per signature: on arm64 it is called with the target
/// method's own calling convention, not as a variadic function. A method that returns a struct too
/// big for registers goes through <c>objc_msgSend_stret</c> on x64, which arm64 does not have;
/// <see cref="SendRect"/> picks the right one.
/// </para>
/// </summary>
internal static class ObjC
{
	private const string Library = "/usr/lib/libobjc.A.dylib";

	[StructLayout(LayoutKind.Sequential)]
	public struct NSSize
	{
		public double Width;
		public double Height;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct NSPoint
	{
		public double X;
		public double Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	public struct NSRect
	{
		public double X;
		public double Y;
		public double Width;
		public double Height;
	}

	[DllImport(Library)]
	public static extern IntPtr objc_getClass(string name);

	[DllImport(Library)]
	public static extern IntPtr sel_registerName(string name);

	[DllImport(Library)]
	public static extern IntPtr objc_allocateClassPair(IntPtr superclass, string name, nuint extraBytes);

	[DllImport(Library)]
	public static extern void objc_registerClassPair(IntPtr cls);

	[DllImport(Library)]
	[return: MarshalAs(UnmanagedType.I1)]
	public static extern bool class_addMethod(IntPtr cls, IntPtr selector, IntPtr implementation, string types);

	[DllImport(Library)]
	public static extern IntPtr objc_autoreleasePoolPush();

	[DllImport(Library)]
	public static extern void objc_autoreleasePoolPop(IntPtr pool);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, double argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, double first, double second);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern double SendDouble(IntPtr receiver, IntPtr selector);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern ulong SendULong(IntPtr receiver, IntPtr selector);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr bytes, nuint length);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern IntPtr Send(IntPtr receiver, IntPtr selector, ulong argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern void Send(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.I1)] bool argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern void Send(IntPtr receiver, IntPtr selector, NSSize argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern void Send(IntPtr receiver, IntPtr selector, NSRect argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern void SendInteger(IntPtr receiver, IntPtr selector, long argument);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	public static extern bool SendBool(IntPtr receiver, IntPtr selector, long argument);

	// Two doubles come back in registers on both x64 and arm64.
	[DllImport(Library, EntryPoint = "objc_msgSend")]
	public static extern NSSize SendSize(IntPtr receiver, IntPtr selector);

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	private static extern NSRect SendRectArm64(IntPtr receiver, IntPtr selector);

	[DllImport(Library, EntryPoint = "objc_msgSend_stret")]
	private static extern void SendRectX64(out NSRect result, IntPtr receiver, IntPtr selector);

	public static NSRect SendRect(IntPtr receiver, IntPtr selector)
	{
		if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
		{
			return SendRectArm64(receiver, selector);
		}

		SendRectX64(out var result, receiver, selector);
		return result;
	}

	[DllImport(Library, EntryPoint = "objc_msgSend")]
	private static extern NSRect SendRectArm64(IntPtr receiver, IntPtr selector, NSRect argument);

	[DllImport(Library, EntryPoint = "objc_msgSend_stret")]
	private static extern void SendRectX64(out NSRect result, IntPtr receiver, IntPtr selector, NSRect argument);

	public static NSRect SendRect(IntPtr receiver, IntPtr selector, NSRect argument)
	{
		if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
		{
			return SendRectArm64(receiver, selector, argument);
		}

		SendRectX64(out var result, receiver, selector, argument);
		return result;
	}

	public static IntPtr Class(string name) => objc_getClass(name);

	public static IntPtr Selector(string name) => sel_registerName(name);
}
