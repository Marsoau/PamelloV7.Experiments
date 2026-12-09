using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osuTK;
using SDL;

namespace PamelloV7.Experiments.Game;

/// <summary>
/// Text dragged onto the window from other apps (a selection from a browser, an editor, ...).
/// osu!framework only passes on dropped files, so this watches SDL's drop events itself: while something is dragged over
/// the window <see cref="IsDragging"/> is set and <see cref="DragPosition"/> follows it; dropping text raises
/// <see cref="TextDropped"/>. Positions are in screen space (window client pixels), like the game's input.
/// Cached for the whole game; consumers check <see cref="IsDragging"/> each frame and subscribe to <see cref="TextDropped"/>.
/// </summary>
public partial class ExternalTextDrop : Component
{
    /// <summary>Text was dropped at a screen-space position. Raised on the update thread.</summary>
    public event Action<string, Vector2> TextDropped;

    /// <summary>Something is being dragged over the window (it may turn out to be files, which aren't passed on).</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Where the drag is, in screen space.</summary>
    public Vector2 DragPosition { get; private set; }

    private readonly record struct DropEvent(SDL_EventType Type, string Text, Vector2 Position);

    // Filled on the window thread (where SDL raises the events), emptied on the update thread.
    private static readonly ConcurrentQueue<DropEvent> events = new();
    private static IntPtr windowHandle;
    private static bool installed;

    private readonly List<string> droppedTexts = new();

    /// <summary>Starts watching SDL's drop events for the window <paramref name="handle"/>. Once per process.</summary>
    public static unsafe bool Install(IntPtr handle) {
        if (installed) return true;
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero) return false;

        windowHandle = handle;

        if (!SDL3.SDL_EventEnabled(SDL_EventType.SDL_EVENT_DROP_TEXT))
            Logger.Log("SDL text drops are disabled; dragging text onto the window won't work.", level: LogLevel.Important);

        installed = SDL3.SDL_AddEventWatch(&onEvent, IntPtr.Zero);
        return installed;
    }

    // Called by SDL on the thread that pushes the event (the window thread), before the game sees it.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe SDLBool onEvent(IntPtr userdata, SDL_Event* e) {
        try {
            var type = (SDL_EventType)e->type;

            switch (type) {
                case SDL_EventType.SDL_EVENT_DROP_BEGIN:
                case SDL_EventType.SDL_EVENT_DROP_POSITION:
                case SDL_EventType.SDL_EVENT_DROP_COMPLETE:
                    events.Enqueue(new DropEvent(type, null, cursorPosition()));
                    break;

                case SDL_EventType.SDL_EVENT_DROP_TEXT:
                    events.Enqueue(new DropEvent(type, Marshal.PtrToStringUTF8((IntPtr)e->drop.data), cursorPosition()));
                    break;
            }
        }
        catch {
            // Never let an exception cross into native code.
        }

        return true;
    }

    protected override void Update() {
        base.Update();

        while (events.TryDequeue(out var e)) {
            switch (e.Type) {
                case SDL_EventType.SDL_EVENT_DROP_BEGIN:
                    IsDragging = true;
                    droppedTexts.Clear();
                    DragPosition = e.Position;
                    break;

                case SDL_EventType.SDL_EVENT_DROP_POSITION:
                    IsDragging = true;
                    DragPosition = e.Position;
                    break;

                case SDL_EventType.SDL_EVENT_DROP_TEXT:
                    DragPosition = e.Position;
                    if (!string.IsNullOrWhiteSpace(e.Text)) droppedTexts.Add(e.Text);
                    break;

                // The drag ended: dropped (after the TEXT events, if it was text) or left the window.
                case SDL_EventType.SDL_EVENT_DROP_COMPLETE:
                    IsDragging = false;

                    if (droppedTexts.Count > 0) {
                        string text = string.Join("\n", droppedTexts);
                        droppedTexts.Clear();
                        TextDropped?.Invoke(text, DragPosition);
                    }

                    break;
            }
        }
    }

    // During a drag-and-drop the cursor is where the drag is. Client pixels, like the game's screen space.
    private static Vector2 cursorPosition() {
        if (!GetCursorPos(out var point)) return Vector2.Zero;

        ScreenToClient(windowHandle, ref point);
        return new Vector2(point.X, point.Y);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hwnd, ref POINT point);
}
