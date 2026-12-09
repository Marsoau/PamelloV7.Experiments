using System;
using System.Runtime.InteropServices;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-only: sees the game window's messages before SDL does (window subclassing).
/// </summary>
public static class WindowMessageHook
{
    /// <summary>
    /// Return true to swallow the message (SDL and Windows' default handling won't see it).
    /// Runs on the window's thread.
    /// </summary>
    public delegate bool MessageFilter(uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Runs after SDL/Windows handled the message and may change what it returns.
    /// Runs on the window's thread.
    /// </summary>
    public delegate void ResultFilter(uint msg, IntPtr wParam, IntPtr lParam, ref IntPtr result);

    /// <summary>
    /// Whether the user is currently dragging or resizing the window (between WM_ENTERSIZEMOVE and WM_EXITSIZEMOVE).
    /// </summary>
    public static bool InMoveSizeLoop => inMoveSizeLoop;

    private static volatile bool inMoveSizeLoop;

    /// <summary>
    /// Raised on the window's thread right when the user lets go after dragging/resizing the window,
    /// before osu!framework processes the window events that piled up during the drag.
    /// </summary>
    public static event Action MoveSizeEnded;

    private const int GWLP_WNDPROC = -4;
    private const uint WM_ENTERSIZEMOVE = 0x0231;
    private const uint WM_EXITSIZEMOVE = 0x0232;

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    // Kept in fields so the GC never collects the delegate while Windows still calls it.
    private static WndProc wndProc;
    private static IntPtr originalWndProc;
    private static MessageFilter filters;
    private static ResultFilter resultFilters;

    /// <summary>Subclasses the window (once) and adds a <see cref="ResultFilter"/>.</summary>
    /// <returns>Whether the hook is installed.</returns>
    public static bool AddResultFilter(IntPtr handle, ResultFilter filter) {
        if (!Install(handle)) return false;

        resultFilters += filter;
        return true;
    }

    /// <summary>
    /// Subclasses the window (once) and adds <paramref name="filter"/> if given.
    /// </summary>
    /// <returns>Whether the hook is installed.</returns>
    public static bool Install(IntPtr handle, MessageFilter filter = null) {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero) return false;

        if (filter != null) filters += filter;
        if (wndProc != null) return true;

        wndProc = hook;
        originalWndProc = SetWindowLongPtr(handle, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(wndProc));

        if (originalWndProc == IntPtr.Zero) {
            wndProc = null;
            return false;
        }

        return true;
    }

    private static IntPtr hook(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg == WM_ENTERSIZEMOVE) {
            inMoveSizeLoop = true;
        }
        else if (msg == WM_EXITSIZEMOVE) {
            inMoveSizeLoop = false;

            try {
                MoveSizeEnded?.Invoke();
            }
            catch (Exception e) {
                osu.Framework.Logging.Logger.Error(e, "WindowMessageHook: MoveSizeEnded handler failed");
            }
        }

        if (filters != null) {
            foreach (MessageFilter filter in filters.GetInvocationList()) {
                if (filter(msg, wParam, lParam))
                    return IntPtr.Zero;
            }
        }

        var result = CallWindowProc(originalWndProc, hwnd, msg, wParam, lParam);

        if (resultFilters != null) {
            foreach (ResultFilter filter in resultFilters.GetInvocationList())
                filter(msg, wParam, lParam, ref result);
        }

        return result;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
}
