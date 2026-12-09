using System;
using System.Runtime.InteropServices;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-only: keeps the window's client area at a fixed width:height ratio while the user resizes it.
/// Whichever edge or corner is dragged decides the size; the other dimension follows.
/// </summary>
public static class WindowAspectRatioLock
{
    private const uint WM_SIZING = 0x0214;

    private const int WMSZ_LEFT = 1;
    private const int WMSZ_RIGHT = 2;
    private const int WMSZ_TOP = 3;
    private const int WMSZ_TOPLEFT = 4;
    private const int WMSZ_TOPRIGHT = 5;
    private const int WMSZ_BOTTOM = 6;
    private const int WMSZ_BOTTOMLEFT = 7;
    private const int WMSZ_BOTTOMRIGHT = 8;

    private static IntPtr windowHandle;
    private static float ratio;
    private static Func<int> excludedHeight;

    /// <param name="handle">The window (HWND).</param>
    /// <param name="aspectRatio">Width / height of the client area, minus <paramref name="excludedTopHeight"/>.</param>
    /// <param name="excludedTopHeight">Client pixels at the top that don't take part in the ratio (e.g. a game-drawn title bar).</param>
    /// <returns>Whether the lock is active.</returns>
    public static bool Install(IntPtr handle, float aspectRatio, Func<int> excludedTopHeight = null) {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero || aspectRatio <= 0) return false;

        bool first = windowHandle == IntPtr.Zero;

        windowHandle = handle;
        ratio = aspectRatio;
        excludedHeight = excludedTopHeight;

        return !first || WindowMessageHook.Install(handle, filter);
    }

    private static bool filter(uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg != WM_SIZING || lParam == IntPtr.Zero) return false;

        // The proposed outer window rect; client area = rect minus borders/title bar (constant while resizing).
        var rect = Marshal.PtrToStructure<RECT>(lParam);
        if (!GetWindowRect(windowHandle, out RECT window) || !GetClientRect(windowHandle, out RECT client)) return false;

        int borderWidth = (window.Right - window.Left) - client.Right;
        // An excluded top part (title bar) is treated like border: it keeps its height while the rest scales.
        int borderHeight = (window.Bottom - window.Top) - client.Bottom + (excludedHeight?.Invoke() ?? 0);

        int clientWidth = rect.Right - rect.Left - borderWidth;
        int clientHeight = rect.Bottom - rect.Top - borderHeight;

        int edge = wParam.ToInt32();

        // Side edges: the dragged dimension wins. Corners: whichever dimension grew relatively more wins,
        // so the window follows the pointer in both directions.
        bool widthDrives = edge switch
        {
            WMSZ_LEFT or WMSZ_RIGHT => true,
            WMSZ_TOP or WMSZ_BOTTOM => false,
            _ => clientWidth / ratio >= clientHeight,
        };

        if (widthDrives)
            clientHeight = (int)MathF.Round(clientWidth / ratio);
        else
            clientWidth = (int)MathF.Round(clientHeight * ratio);

        int width = clientWidth + borderWidth;
        int height = clientHeight + borderHeight;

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

        // Let SDL and Windows carry on with the adjusted rect.
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
}
