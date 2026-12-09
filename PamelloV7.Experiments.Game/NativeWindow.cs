using System;
using System.Reflection;
using System.Runtime.InteropServices;
using osu.Framework.Platform;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-specific helpers for the game's native window. All methods are no-ops / defaults on other platforms.
/// </summary>
public static class NativeWindow
{
    private static Type handleOwnerType;
    private static PropertyInfo handleProperty;

    /// <summary>
    /// DPI scale (Windows display scaling, e.g. 1.5 for 150%) of the monitor the window is currently on.
    /// osu!framework sizes its window in raw pixels, so <see cref="IWindow.Scale"/> stays 1 on Windows; this asks the OS directly.
    /// </summary>
    public static float GetDpiScale(IWindow window) {
        if (window is null) return 1;

        if (OperatingSystem.IsWindows()) {
            IntPtr handle = GetHandle(window);

            if (handle != IntPtr.Zero) {
                uint dpi = GetDpiForWindow(handle);
                if (dpi > 0) return dpi / 96f;
            }
        }

        return window.Scale > 0 ? window.Scale : 1;
    }

    /// <summary>
    /// Makes the window never become the active/foreground window when clicked or touched
    /// (like the on-screen keyboard), so whatever window had focus keeps it. Also keeps it above other windows.
    /// </summary>
    /// <returns>Whether the styles were applied.</returns>
    public static bool MakeNonActivatingTopmost(IWindow window) {
        if (!OperatingSystem.IsWindows()) return false;

        IntPtr handle = GetHandle(window);
        if (handle == IntPtr.Zero) return false;

        long exStyle = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
        exStyle |= WS_EX_NOACTIVATE | WS_EX_TOPMOST;
        // Non-activating windows are hidden from the taskbar by default; keep it there.
        exStyle |= WS_EX_APPWINDOW;
        SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(exStyle));

        bool applied = SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        return SetTopmost(window, true) && applied;
    }

    /// <summary>
    /// Pinned: on top of other windows and never activated by clicks / touches (whatever app had focus keeps it).
    /// Unpinned: a normal window, in the normal z-order, that takes focus when used.
    /// </summary>
    /// <returns>Whether it was applied.</returns>
    public static bool SetPinned(IWindow window, bool pinned) {
        if (!OperatingSystem.IsWindows()) return false;

        IntPtr handle = GetHandle(window);
        if (handle == IntPtr.Zero) return false;

        long exStyle = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
        exStyle = pinned ? exStyle | WS_EX_NOACTIVATE : exStyle & ~WS_EX_NOACTIVATE;
        SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(exStyle));

        return SetTopmost(window, pinned);
    }

    /// <summary>Whether the window is currently non-activating (see <see cref="SetPinned"/>).</summary>
    public static bool IsNonActivating(IntPtr handle) =>
        OperatingSystem.IsWindows() && (GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64() & WS_EX_NOACTIVATE) != 0;

    /// <summary>
    /// Pins the window above all normal windows, or unpins it back into the normal z-order (without activating it).
    /// </summary>
    /// <returns>Whether it was applied.</returns>
    public static bool SetTopmost(IWindow window, bool topmost) {
        if (!OperatingSystem.IsWindows()) return false;

        IntPtr handle = GetHandle(window);
        if (handle == IntPtr.Zero) return false;

        // SDL re-sets the z-order on moves / resizes it does ("not topmost" unless it thinks the window is always on top),
        // which would silently unpin the window. Guard against that at the Windows level, whatever SDL version is used.
        if (!topmostGuardInstalled)
            topmostGuardInstalled = WindowMessageHook.Install(handle, keepTopmost);

        keepOnTop = topmost;
        return SetWindowPos(handle, topmost ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private static bool topmostGuardInstalled;
    private static volatile bool keepOnTop;

    /// <summary>While pinned, turns any z-order change (e.g. SDL's "not topmost") back into "topmost".</summary>
    private static bool keepTopmost(uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg != WM_WINDOWPOSCHANGING || !keepOnTop || lParam == IntPtr.Zero) return false;

        // WINDOWPOS { HWND hwnd; HWND hwndInsertAfter; int x, y, cx, cy; UINT flags; }
        uint flags = (uint)Marshal.ReadInt32(lParam, IntPtr.Size * 2 + 16);
        if ((flags & SWP_NOZORDER) != 0) return false;

        // By the time we see it, Windows has already turned HWND_NOTOPMOST into "after <some window>",
        // so any z-order change while pinned is made "topmost" again.
        if (Marshal.ReadIntPtr(lParam, IntPtr.Size) != HWND_TOPMOST)
            Marshal.WriteIntPtr(lParam, IntPtr.Size, HWND_TOPMOST);

        return false;
    }
    /// <summary>
    /// The window's client area (no borders/title bar) in screen pixels, or null if unavailable.
    /// </summary>
    public static System.Drawing.Rectangle? GetClientScreenBounds(IWindow window) {
        if (!OperatingSystem.IsWindows()) return null;

        IntPtr handle = GetHandle(window);
        if (handle == IntPtr.Zero || !GetClientRect(handle, out RECT rect)) return null;

        var topLeft = new POINT();
        if (!ClientToScreen(handle, ref topLeft)) return null;

        return new System.Drawing.Rectangle(topLeft.X, topLeft.Y, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    /// <summary>
    /// Native window handle (HWND on Windows), or <see cref="IntPtr.Zero"/> if unavailable.
    /// </summary>
    public static IntPtr GetHandle(IWindow window) {
        if (window is null) return IntPtr.Zero;
        if (window is IGraphicsSurface surface) return surface.WindowHandle;

        // The desktop host's SDL windows expose WindowHandle without implementing IGraphicsSurface.
        Type type = window.GetType();

        if (type != handleOwnerType) {
            handleOwnerType = type;
            handleProperty = type.GetProperty("WindowHandle", BindingFlags.Public | BindingFlags.Instance);
        }

        return handleProperty?.GetValue(window) is IntPtr handle ? handle : IntPtr.Zero;
    }

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOPMOST = 0x00000008;
    private const long WS_EX_APPWINDOW = 0x00040000;
    private const long WS_EX_NOACTIVATE = 0x08000000;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint WM_WINDOWPOSCHANGING = 0x0046;
    private const uint SWP_FRAMECHANGED = 0x0020;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
