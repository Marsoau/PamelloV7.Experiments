using System;
using System.Drawing;
using System.Runtime.InteropServices;
using PamelloV7.Experiments.Game.Elements.Window;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-only: the window's size rules, enforced where Windows decides sizes, so nothing has to correct the window afterwards.
/// <list type="bullet">
/// <item>Minimum size: the minimum content size at the monitor's scale, plus the title bar.</item>
/// <item>Resizing keeps the content's proportions (the title bar doesn't scale, so it's left out of the ratio). No maximum size.</item>
/// <item>Moving to a monitor with another scale keeps the window's size in Windows-scaled pixels, like other apps
/// (SDL would keep the raw pixel size, making the window look 1.5x bigger or smaller).</item>
/// <item>Maximising fills the monitor's work area, whatever its proportions.</item>
/// </list>
/// </summary>
public static class WindowSizing
{
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const uint WM_SIZING = 0x0214;
    private const uint WM_DPICHANGED = 0x02E0;
    private const uint WM_GETDPISCALEDSIZE = 0x02E4;
    private const uint WM_WINDOWPOSCHANGED = 0x0047;
    private const uint WM_ENTERSIZEMOVE = 0x0231;
    private const uint WM_EXITSIZEMOVE = 0x0232;

    private const int WMSZ_LEFT = 1;
    private const int WMSZ_RIGHT = 2;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;
    private const int WMSZ_BOTTOMLEFT = 7;

    private static IntPtr windowHandle;
    private static Size minContent;

    // The window's DPI as of the last WM_DPICHANGED, and whether we sized the window for the upcoming one (WM_GETDPISCALEDSIZE).
    // Only touched on the window's thread.
    private static uint knownDpi;
    private static bool sizedForNewDpi;

    // The window's (client) width in Windows-scaled pixels, i.e. independent of the monitor's scale. Only updated when
    // the size is settled (resized by the user, or set while not being dragged), never from a size mid-DPI-change:
    // Windows can ask for the size at another DPI several times while the window straddles monitors, and scaling the
    // current pixel size each time would compound (the window grew 1.5x per ask until it crashed).
    private static float logicalWidth;
    private static bool inMoveSize;

    /// <param name="handle">The window (HWND).</param>
    /// <param name="minContentSize">Smallest content size (below the title bar), in Windows-scaled pixels; also sets the content's proportions.</param>
    /// <returns>Whether the rules are active.</returns>
    public static bool Install(IntPtr handle, Size minContentSize) {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero || minContentSize.Width <= 0 || minContentSize.Height <= 0) return false;

        windowHandle = handle;
        minContent = minContentSize;
        knownDpi = GetDpiForWindow(handle);
        rememberSize();

        return WindowMessageHook.AddHandler(handle, beforeDefault) && WindowMessageHook.AddResultFilter(handle, afterDefault);
    }

    /// <summary>
    /// Client size (physical px) for a window of <paramref name="clientWidth"/> at a DPI: the content at the right proportions,
    /// plus the part of the title bar the game draws (Windows' top border makes up the rest of it).
    /// </summary>
    public static Size ClientSizeFor(int clientWidth, uint dpi, int topBorder) =>
        new(clientWidth, (int)MathF.Round(clientWidth * (float)minContent.Height / minContent.Width) + titleBarPixels(dpi, topBorder));

    /// <summary>Client width (physical px) for a client height at a DPI (the inverse of <see cref="ClientSizeFor"/>).</summary>
    private static int clientWidthFor(int clientHeight, uint dpi, int topBorder) =>
        (int)MathF.Round((clientHeight - titleBarPixels(dpi, topBorder)) * (float)minContent.Width / minContent.Height);

    /// <summary>
    /// The minimum content is scaled at least this much, whatever the monitor's scale: the size it has on a 150% monitor
    /// is the smallest that's comfortable, so 100% monitors get the same pixel size. Higher scales still scale it up.
    /// </summary>
    private const float min_content_scale = 1.5f;

    /// <summary>The smallest client size at a DPI.</summary>
    public static Size MinClientSize(uint dpi, int topBorder) =>
        ClientSizeFor((int)MathF.Round(minContent.Width * MathF.Max(dpi / 96f, min_content_scale)), dpi, topBorder);

    private static int titleBarPixels(uint dpi, int topBorder) {
        float scale = dpi / 96f;
        return (int)MathF.Round(TitleBar.DrawnHeight(topBorder, scale) * scale);
    }

    /// <summary>
    /// A window size (physical px) that keeps the content's proportions, at least the minimum size, and fits in
    /// <paramref name="workArea"/>, starting from a wanted client width. For restoring a saved size.
    /// </summary>
    public static Size FitClientSize(int clientWidth, uint dpi, Size workArea) {
        if (!frameFor(dpi, out var frame)) frame = default;
        int topBorder = frame.Height / 2;

        var min = MinClientSize(dpi, topBorder);
        var size = ClientSizeFor(Math.Max(clientWidth, min.Width), dpi, topBorder);

        // Too big for the monitor: shrink (keeping proportions) until the whole window fits, but never below the minimum.
        if (size.Width + frame.Width > workArea.Width)
            size = ClientSizeFor(workArea.Width - frame.Width, dpi, topBorder);
        if (size.Height + frame.Height > workArea.Height)
            size = ClientSizeFor(clientWidthFor(workArea.Height - frame.Height, dpi, topBorder), dpi, topBorder);

        return size.Width < min.Width ? min : size;
    }

    /// <summary>Resizes a normal (not maximised / minimised) window to a client size, keeping its top-left corner.</summary>
    public static void SetClientSize(Size size) {
        if (windowHandle == IntPtr.Zero || IsZoomed(windowHandle) || IsIconic(windowHandle)) return;
        if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return;
        if (client.Right == size.Width && client.Bottom == size.Height) return;

        SetWindowPos(windowHandle, IntPtr.Zero, 0, 0,
            size.Width + (window.Right - window.Left) - client.Right,
            size.Height + (window.Bottom - window.Top) - client.Bottom,
            SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Records the current (normal) size as <see cref="logicalWidth"/>.</summary>
    private static void rememberSize() {
        if (IsZoomed(windowHandle) || IsIconic(windowHandle) || !GetClientRect(windowHandle, out RECT client) || client.Right <= 0) return;

        uint dpi = GetDpiForWindow(windowHandle);
        if (dpi > 0) logicalWidth = client.Right * 96f / dpi;
    }

    private static IntPtr? beforeDefault(uint msg, IntPtr wParam, IntPtr lParam) {
        switch (msg) {
            case WM_ENTERSIZEMOVE:
                inMoveSize = true;
                return null;

            case WM_EXITSIZEMOVE:
                // Only a resize sets a new size: after a plain move, keep the size from before it (a move onto a monitor
                // where that's below the minimum makes the window bigger, and moving back should undo that).
                inMoveSize = false;
                return null;

            case WM_SIZING:
                keepProportions(wParam.ToInt32(), lParam);
                return null; // SDL and Windows carry on with the adjusted rect

            case WM_GETDPISCALEDSIZE:
                // Interactive drag onto a monitor with another scale: Windows asks what size the window should be there.
                sizedForNewDpi = scaledSizeForDpi((uint)wParam.ToInt64(), lParam);
                return sizedForNewDpi ? new IntPtr(1) : null;
        }

        return null;
    }

    private static void afterDefault(uint msg, IntPtr wParam, IntPtr lParam, ref IntPtr result) {
        switch (msg) {
            case WM_GETMINMAXINFO:
                limits(lParam);
                break;

            case WM_WINDOWPOSCHANGED:
                // Sized some other way than by dragging (e.g. Snap, or at startup): that's the size to keep now.
                if (!inMoveSize) rememberSize();
                break;

            case WM_DPICHANGED: {
                // While dragging, the suggested rect has the size we gave (above): apply it right away (Windows would only
                // on the next pointer move, showing the old size for a moment). Any other DPI change (e.g. SDL placing the
                // window on another monitor) kept a size meant for the old DPI's frame: the frame changing thickness would
                // eat into the client area, and the title bar's pixel height changed too, so re-fit it.
                if (!IsZoomed(windowHandle) && !IsIconic(windowHandle)) {
                    if (sizedForNewDpi && lParam != IntPtr.Zero) {
                        var suggested = Marshal.PtrToStructure<RECT>(lParam);
                        SetWindowPos(windowHandle, IntPtr.Zero, suggested.Left, suggested.Top, suggested.Right - suggested.Left, suggested.Bottom - suggested.Top,
                            SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                    else if (!sizedForNewDpi)
                        refit(knownDpi);
                }

                sizedForNewDpi = false;
                knownDpi = (uint)(wParam.ToInt64() & 0xFFFF);
                break;
            }
        }
    }

    /// <summary>While the user drags an edge or corner: the dragged dimension decides, the other one follows.</summary>
    private static void keepProportions(int edge, IntPtr lParam) {
        if (lParam == IntPtr.Zero) return;

        var rect = Marshal.PtrToStructure<RECT>(lParam);
        if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return;

        uint dpi = GetDpiForWindow(windowHandle);
        int frameWidth = (window.Right - window.Left) - client.Right;
        int frameHeight = (window.Bottom - window.Top) - client.Bottom;
        int topBorder = frameHeight / 2;

        int clientWidth = rect.Right - rect.Left - frameWidth;
        int clientHeight = rect.Bottom - rect.Top - frameHeight;

        // Side edges: the dragged dimension wins. Corners: whichever dimension grew relatively more wins,
        // so the window follows the pointer in both directions.
        bool widthDrives = edge switch
        {
            WMSZ_LEFT or WMSZ_RIGHT => true,
            WMSZ_TOP or WMSZ_BOTTOM => false,
            _ => clientWidth >= clientWidthFor(clientHeight, dpi, topBorder),
        };

        var min = MinClientSize(dpi, topBorder);
        var size = ClientSizeFor(Math.Max(min.Width, widthDrives ? clientWidth : clientWidthFor(clientHeight, dpi, topBorder)), dpi, topBorder);

        int width = size.Width + frameWidth;
        int height = size.Height + frameHeight;

        // Move the edge(s) being dragged; the opposite ones stay where they are.
        if (edge is WMSZ_LEFT or WMSZ_TOPLEFT or WMSZ_BOTTOMLEFT)
            rect.Left = rect.Right - width;
        else
            rect.Right = rect.Left + width;

        if (edge is WMSZ_TOP or WMSZ_TOPLEFT or WMSZ_TOPRIGHT)
            rect.Top = rect.Bottom - height;
        else
            rect.Bottom = rect.Top + height;

        Marshal.StructureToPtr(rect, lParam, false);

        if (dpi > 0) logicalWidth = size.Width * 96f / dpi;
    }

    /// <summary>
    /// Window size at <paramref name="newDpi"/>: same size in Windows-scaled pixels (content scaled by the DPI change),
    /// height fitted to the title bar's height at the new scale.
    /// </summary>
    private static bool scaledSizeForDpi(uint newDpi, IntPtr lParam) {
        if (lParam == IntPtr.Zero || newDpi == 0 || logicalWidth <= 0 || !frameFor(newDpi, out var frame)) return false;

        int width = (int)MathF.Round(logicalWidth * newDpi / 96f);
        var size = ClientSizeFor(Math.Max(width, MinClientSize(newDpi, frame.Height / 2).Width), newDpi, frame.Height / 2);

        // SIZE { int cx, cy; }: the whole window's size
        Marshal.WriteInt32(lParam, 0, size.Width + frame.Width);
        Marshal.WriteInt32(lParam, 4, size.Height + frame.Height);
        return true;
    }

    /// <summary>
    /// After a DPI change: the client width the window was sized for (its width minus the frame at <paramref name="sizedForDpi"/>),
    /// with the height fitted to it at the current DPI.
    /// </summary>
    private static void refit(uint sizedForDpi) {
        if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return;
        if (!frameFor(sizedForDpi, out var intendedFrame)) return;

        uint dpi = GetDpiForWindow(windowHandle);
        int frameWidth = (window.Right - window.Left) - client.Right;
        int frameHeight = (window.Bottom - window.Top) - client.Bottom;
        int topBorder = frameHeight / 2;

        int width = (window.Right - window.Left) - intendedFrame.Width;
        var size = ClientSizeFor(Math.Max(width, MinClientSize(dpi, topBorder).Width), dpi, topBorder);
        if (size.Width == client.Right && size.Height == client.Bottom) return;

        SetWindowPos(windowHandle, IntPtr.Zero, 0, 0, size.Width + frameWidth, size.Height + frameHeight,
            SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>
    /// Minimum size (current DPI), and maximising to the work area of the window's monitor. Without a native caption
    /// Windows would maximise over the whole monitor (taskbar included); the frame stays just outside the work area, like normal windows.
    /// </summary>
    private static void limits(IntPtr lParam) {
        if (lParam == IntPtr.Zero) return;

        var minMax = Marshal.PtrToStructure<MINMAXINFO>(lParam);

        // The frame is computed for the DPI rather than measured from the window: a minimised window has no client area,
        // and measuring it then made restoring to maximised end up oversized and off-screen.
        uint dpi = GetDpiForWindow(windowHandle);
        if (frameFor(dpi, out var frame)) {
            var min = MinClientSize(dpi, frame.Height / 2);
            minMax.ptMinTrackSize = new POINT { X = min.Width + frame.Width, Y = min.Height + frame.Height };
        }

        // No maximum size: SDL may have set one; put back what Windows would allow by default.
        minMax.ptMaxTrackSize = new POINT { X = GetSystemMetrics(SM_CXMAXTRACK), Y = GetSystemMetrics(SM_CYMAXTRACK) };

        var monitor = MonitorFromWindow(windowHandle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info)
                                   && GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out uint monitorDpi, out _) == 0
                                   && frameFor(monitorDpi, out var maxFrame)) {
            int left = maxFrame.Width / 2, top = maxFrame.Height / 2;
            minMax.ptMaxPosition = new POINT { X = info.rcWork.Left - info.rcMonitor.Left - left, Y = info.rcWork.Top - info.rcMonitor.Top - top };
            minMax.ptMaxSize = new POINT { X = info.rcWork.Right - info.rcWork.Left + maxFrame.Width, Y = info.rcWork.Bottom - info.rcWork.Top + maxFrame.Height };
        }

        Marshal.StructureToPtr(minMax, lParam, false);
    }

    /// <summary>The window's frame (window size minus client size) at a DPI, for its current styles. The same on all sides (no caption).</summary>
    private static bool frameFor(uint dpi, out Size frame) {
        frame = default;
        if (windowHandle == IntPtr.Zero || dpi == 0) return false;

        uint style = (uint)GetWindowLongPtr(windowHandle, GWL_STYLE).ToInt64();
        uint exStyle = (uint)GetWindowLongPtr(windowHandle, GWL_EXSTYLE).ToInt64();

        var rect = new RECT();
        if (!AdjustWindowRectExForDpi(ref rect, style, false, exStyle, dpi)) return false;

        frame = new Size(rect.Right - rect.Left, rect.Bottom - rect.Top);
        return true;
    }

    private const int GWL_STYLE = -16;
    private const int GWL_EXSTYLE = -20;
    private const int SM_CXMAXTRACK = 59;
    private const int SM_CYMAXTRACK = 60;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int MDT_EFFECTIVE_DPI = 0;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;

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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AdjustWindowRectExForDpi(ref RECT rect, uint style, [MarshalAs(UnmanagedType.Bool)] bool menu, uint exStyle, uint dpi);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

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
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
