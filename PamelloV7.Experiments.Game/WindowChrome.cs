using System;
using System.Runtime.InteropServices;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-only: replaces the native title bar with one drawn by the game.
/// The window keeps its resizable frame (so resizing, Snap, shadow and rounded corners still come from Windows);
/// only the native caption is removed. The game reports where its own caption is (<see cref="Publish"/>) and
/// Windows is told that area is the caption (WM_NCHITTEST), so dragging, double-click-to-maximise and Snap work there.
/// </summary>
public static class WindowChrome
{
    private const int GWL_STYLE = -16;
    private const long WS_CAPTION = 0x00C00000;

    private const uint WM_NCHITTEST = 0x0084;
    private const int HTCLIENT = 1;
    private const int HTCAPTION = 2;

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWCP_ROUND = 2;

    /// <summary>Colour as a Win32 COLORREF (0x00BBGGRR).</summary>
    private static int colorRef(osu.Framework.Graphics.Colour4 colour) =>
        (int)(colour.R * 255) | ((int)(colour.G * 255) << 8) | ((int)(colour.B * 255) << 16);

    private static IntPtr windowHandle;

    // The game's caption, in client pixels, published from the update thread and read on the window's thread.
    private static volatile int captionHeight;
    private static volatile int captionLeft;
    private static volatile int captionRight;

    /// <summary>Height of the game-drawn title bar in client pixels (0 until it's laid out).</summary>
    public static int CaptionHeight => captionHeight;

    /// <summary>
    /// Height of Windows' top resize border, in physical pixels: a strip just above the client area, painted in the
    /// title bar's colour, so it visually adds to the bar. 0 while maximised (the border is off-screen then).
    /// Removing it entirely would break SDL's window size calculations (the window would grow on every re-size by SDL).
    /// </summary>
    public static int TopBorderHeight {
        get {
            if (windowHandle == IntPtr.Zero || IsZoomed(windowHandle)) return 0;
            if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return 0;

            // No caption: the frame is the same on all sides, so the top border is half the height difference.
            return Math.Max(0, ((window.Bottom - window.Top) - client.Bottom) / 2);
        }
    }

    /// <returns>Whether the native title bar was replaced.</returns>
    public static bool Install(IntPtr handle) {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero) return false;

        windowHandle = handle;

        long style = GetWindowLongPtr(handle, GWL_STYLE).ToInt64();
        SetWindowLongPtr(handle, GWL_STYLE, new IntPtr(style & ~WS_CAPTION));

        // Without a caption, Windows 11 would square the corners; keep them rounded like other windows.
        int corners = DWMWCP_ROUND;
        DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corners, sizeof(int));

        // The top resize border stays visible without a caption, painted in the (light) caption colour.
        // Paint it in the title bar's colour instead, so it blends in; and keep the 1px window border subtle.
        int dark = 1;
        DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        int captionColour = colorRef(Elements.Player.PlayerColours.Card);
        DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref captionColour, sizeof(int));
        int borderColour = colorRef(Elements.Player.PlayerColours.Raised);
        DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref borderColour, sizeof(int));

        // Re-evaluate the frame now that the caption is gone.
        SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

        // SDL (3) re-applies its own window style on some state changes (e.g. restoring from maximised), which would
        // bring the native caption back; keep it removed whoever changes the style.
        WindowMessageHook.Install(handle, keepCaptionRemoved);

        return WindowMessageHook.AddResultFilter(handle, hitTest);
    }

    private static bool keepCaptionRemoved(uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg != WM_STYLECHANGING || wParam.ToInt64() != GWL_STYLE || lParam == IntPtr.Zero) return false;

        // STYLESTRUCT { DWORD styleOld; DWORD styleNew; }
        int styleNew = Marshal.ReadInt32(lParam, 4);
        if ((styleNew & WS_CAPTION) == WS_CAPTION)
            Marshal.WriteInt32(lParam, 4, styleNew & ~(int)WS_CAPTION);

        return false;
    }

    /// <summary>
    /// Where the game's caption is, in client pixels: the top <paramref name="height"/> pixels, between
    /// <paramref name="left"/> and <paramref name="right"/> (the title bar's buttons are outside and stay normal game input).
    /// </summary>
    public static void Publish(int height, int left, int right) {
        captionHeight = height;
        captionLeft = left;
        captionRight = right;
    }

    /// <summary>Whether a screen point (physical pixels) is on the game's caption (draggable part of the title bar).</summary>
    public static bool IsCaptionAt(int screenX, int screenY) {
        if (windowHandle == IntPtr.Zero) return false;

        var point = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(windowHandle, ref point)) return false;

        return point.Y >= 0 && point.Y < captionHeight && point.X >= captionLeft && point.X < captionRight;
    }

    private static void hitTest(uint msg, IntPtr wParam, IntPtr lParam, ref IntPtr result) {
        if (msg == WM_GETMINMAXINFO) {
            maximiseToWorkArea(lParam);
            return;
        }

        // Only the client area can be our caption; frame edges keep their resize results.
        if (msg != WM_NCHITTEST || result.ToInt64() != HTCLIENT) return;

        long value = lParam.ToInt64();
        if (IsCaptionAt((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF)))
            result = new IntPtr(HTCAPTION);
    }

    /// <summary>
    /// Without a native caption Windows maximises over the whole monitor, taskbar included.
    /// Maximise to the monitor's work area instead (the frame stays just outside it, like normal windows).
    /// </summary>
    private static void maximiseToWorkArea(IntPtr lParam) {
        if (lParam == IntPtr.Zero) return;

        var monitor = MonitorFromWindow(windowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return;

        // The window's actual frame (window rect minus client rect); with no caption it's the same on all sides.
        // The system metrics can be off by a pixel from what's really used, which would overlap the taskbar.
        if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return;

        int frameX = ((window.Right - window.Left) - client.Right) / 2;
        int frameY = ((window.Bottom - window.Top) - client.Bottom) / 2;
        if (frameX <= 0 || frameY <= 0) return; // already maximised/minimised: keep what Windows computed

        var minMax = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        minMax.ptMaxPosition = new POINT { X = info.rcWork.Left - info.rcMonitor.Left - frameX, Y = info.rcWork.Top - info.rcMonitor.Top - frameY };
        minMax.ptMaxSize = new POINT { X = info.rcWork.Right - info.rcWork.Left + frameX * 2, Y = info.rcWork.Bottom - info.rcWork.Top + frameY * 2 };
        Marshal.StructureToPtr(minMax, lParam, false);
    }

    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;

    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_STYLECHANGING = 0x007C;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
