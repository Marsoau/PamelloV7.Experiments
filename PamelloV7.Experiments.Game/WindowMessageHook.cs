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
    /// Return a result to handle the message yourself (SDL and Windows' default handling won't see it), or null to pass it on.
    /// Runs on the window's thread.
    /// </summary>
    public delegate IntPtr? MessageHandler(uint msg, IntPtr wParam, IntPtr lParam);

    private const int GWLP_WNDPROC = -4;

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    // Kept in fields so the GC never collects the delegate while Windows still calls it.
    private static WndProc wndProc;
    private static IntPtr originalWndProc;
    private static MessageFilter filters;
    private static ResultFilter resultFilters;
    private static MessageHandler handlers;

    /// <summary>Subclasses the window (once) and adds a <see cref="MessageHandler"/>.</summary>
    /// <returns>Whether the hook is installed.</returns>
    public static bool AddHandler(IntPtr handle, MessageHandler handler) {
        if (!Install(handle)) return false;

        handlers += handler;
        return true;
    }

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
        if (handlers != null) {
            foreach (MessageHandler handler in handlers.GetInvocationList()) {
                if (handler(msg, wParam, lParam) is { } handled)
                    return handled;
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
