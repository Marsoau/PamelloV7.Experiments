using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using osu.Framework.Input;
using osu.Framework.Input.Handlers;
using osu.Framework.Input.Handlers.Touch;
using osu.Framework.Input.StateChanges;
using osu.Framework.Input.States;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osuTK;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Windows-only: takes touch input straight from the window's WM_POINTER messages instead of letting it go through
/// Windows' default handling, which also turns every touch into mouse input and moves the system cursor to the finger.
/// Touches are fed into osu!framework's own <see cref="TouchHandler"/>, so the game sees them as normal touch input,
/// while the cursor stays wherever it was.
/// </summary>
public static class NativeTouchInput
{
    private const uint WM_POINTERUPDATE = 0x0245;
    private const uint WM_POINTERDOWN = 0x0246;
    private const uint WM_POINTERUP = 0x0247;
    private const uint WM_POINTERCAPTURECHANGED = 0x024C;

    private const uint PT_TOUCH = 2;
    private const uint POINTER_MESSAGE_FLAG_INCONTACT = 0x4;

    private static IntPtr windowHandle;
    private static ConcurrentQueue<IInput> touchQueue;

    // Windows pointer id -> osu touch slot (Touch1..Touch10) for each finger currently down.
    private static readonly uint?[] slots = new uint?[TouchState.MAX_TOUCH_COUNT];

    // Fingers that started on the title bar's caption; Windows handles those (window dragging).
    private static readonly System.Collections.Generic.HashSet<uint> leftToWindows = new();

    /// <returns>Whether touch is now taken directly from the window.</returns>
    public static bool Install(GameHost host) {
        if (!OperatingSystem.IsWindows() || touchQueue != null) return false;

        IntPtr handle = NativeWindow.GetHandle(host.Window);
        if (handle == IntPtr.Zero) return false;

        // The queue osu!framework's TouchHandler collects input from each frame. It isn't public, but it's
        // the only way to add input to the game's own input pipeline without replacing the (non-extensible) host.
        var touchHandler = host.AvailableInputHandlers.OfType<TouchHandler>().FirstOrDefault();
        var pendingField = typeof(InputHandler).GetField("PendingInputs", BindingFlags.NonPublic | BindingFlags.Instance);

        if (touchHandler?.Enabled.Value != true || pendingField?.GetValue(touchHandler) is not ConcurrentQueue<IInput> queue) {
            Logger.Log("NativeTouchInput: osu!framework's touch handler isn't available; leaving touch to Windows.", level: LogLevel.Important);
            return false;
        }

        touchQueue = queue;
        windowHandle = handle;

        // SDL registers the window for legacy WM_TOUCH messages. We take over from WM_POINTER instead,
        // so make sure SDL doesn't also get the same touches through WM_TOUCH.
        UnregisterTouchWindow(handle);

        return WindowMessageHook.Install(handle, filter);
    }

    private static bool filter(uint msg, IntPtr wParam, IntPtr lParam) {
        if (msg is not (WM_POINTERDOWN or WM_POINTERUPDATE or WM_POINTERUP or WM_POINTERCAPTURECHANGED))
            return false;

        uint pointerId = (uint)(wParam.ToInt64() & 0xFFFF);
        if (!GetPointerType(pointerId, out uint type) || type != PT_TOUCH)
            return false;

        // A finger that starts on the title bar's caption is left to Windows for its whole lifetime,
        // so it drags the window (like it would on a native title bar) instead of going to the game.
        if (msg == WM_POINTERDOWN) {
            long position = lParam.ToInt64();
            if (WindowChrome.IsCaptionAt((short)(position & 0xFFFF), (short)((position >> 16) & 0xFFFF)))
                leftToWindows.Add(pointerId);
        }

        if (leftToWindows.Contains(pointerId)) {
            if (msg is WM_POINTERUP or WM_POINTERCAPTURECHANGED)
                leftToWindows.Remove(pointerId);
            return false;
        }

        // Unpinned, the window is a normal one: touching it takes focus, like a click does.
        // (Windows would do that in its default handling, which we skip so the cursor stays put.)
        if (msg == WM_POINTERDOWN && !NativeWindow.IsNonActivating(windowHandle))
            SetForegroundWindow(windowHandle);

        try {
            handleTouch(msg, pointerId, wParam, lParam);
        }
        catch (Exception e) {
            Logger.Error(e, "NativeTouchInput: failed to handle touch");
        }

        // Not passing it on to the default handling is what stops Windows from
        // converting the touch to mouse input (and moving the cursor).
        return true;
    }

    private static void handleTouch(uint msg, uint pointerId, IntPtr wParam, IntPtr lParam) {
        int slot = Array.IndexOf(slots, pointerId);

        if (msg is WM_POINTERUP or WM_POINTERCAPTURECHANGED) {
            if (slot < 0) return;

            slots[slot] = null;
            touchQueue.Enqueue(new TouchInput(new Touch((TouchSource)slot, toClient(lParam)), false));

            return;
        }

        bool inContact = ((wParam.ToInt64() >> 16) & POINTER_MESSAGE_FLAG_INCONTACT) != 0;
        if (!inContact) return;

        if (slot < 0) {
            if (msg != WM_POINTERDOWN) return;

            slot = Array.IndexOf(slots, null);
            if (slot < 0) return; // More fingers than osu!framework supports.

            slots[slot] = pointerId;
        }

        // Same as osu!framework's own handler: "activate" both starts a touch and moves an active one.
        touchQueue.Enqueue(new TouchInput(new Touch((TouchSource)slot, toClient(lParam)), true));
    }

    /// <summary>
    /// Pointer message position (screen pixels) -> window client pixels, which is what osu!framework's touch input uses.
    /// </summary>
    private static Vector2 toClient(IntPtr lParam) {
        long value = lParam.ToInt64();
        var point = new POINT { X = (short)(value & 0xFFFF), Y = (short)((value >> 16) & 0xFFFF) };
        ScreenToClient(windowHandle, ref point);

        return new Vector2(point.X, point.Y);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerType(uint pointerId, out uint pointerType);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterTouchWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
}
