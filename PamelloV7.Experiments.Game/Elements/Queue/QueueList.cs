using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osuTK;
using osuTK.Input;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Screens;
using PamelloV7.Wrapper.Entities;
using PamelloV7.Wrapper.Extensions;

namespace PamelloV7.Experiments.Game.Elements.Queue;

/// <summary>
/// The selected player's queue, as the server has it (every change shows, whoever made it).
/// <list type="bullet">
/// <item>Tap a position or name: go to that entry. Tap a cover: open the song's page.</item>
/// <item>Swipe: scroll (the mouse wheel and mouse drags too).</item>
/// <item>Hold a position or name, then drag: move the entry. A line shows where it'll go; letting go sends the reordered
/// queue to the server and that's it: the list changes when (and if) the server's queue does.</item>
/// <item>Text dragged in from another app shows the same line and, dropped, goes into the queue there as a PEQL query.</item>
/// <item>Hold a cover: reserved for selecting entries (not there yet).</item>
/// </list>
/// Gestures are handled here rather than per row, and touch directly (the window is never active, so touch can't rely
/// on touch-to-mouse emulation).
/// </summary>
public partial class QueueList : CompositeDrawable
{
    /// <summary>Holding still this long turns a press into a hold.</summary>
    private const double hold_duration = 400;

    /// <summary>Moving further than this (layout units) before the hold makes the press a scroll.</summary>
    private const float move_slop = 6;

    /// <summary>Space above and below the rows, so the drop line fits at either end.</summary>
    private const float list_padding = 4;

    /// <summary>Space between the top of the list and the first entry's cover (for spacing what's above it).</summary>
    public const float TOP_INSET = list_padding + QueueRow.COVER_INSET;


    /// <summary>Near the top / bottom edge, a drag scrolls the list (up to <see cref="edge_scroll_speed"/> units/s).</summary>
    private const float edge_zone = 24;

    private const float edge_scroll_speed = 400;

    /// <summary>Whether it's on screen (its tab is shown), so it should take text dropped onto the window.</summary>
    public bool AcceptsDrops { get; set; }

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    [Resolved(canBeNull: true)]
    private PageStack pages { get; set; }

    [Resolved(canBeNull: true)]
    private ExternalTextDrop textDrop { get; set; }

    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private PamelloWatch watch;

    private readonly QueueScroll scroll;
    private readonly FillFlowContainer<QueueRow> rows;
    private readonly DropLine dropLine;

    // The queue as last shown: song ids by position, and the position being played.
    private int[] entryIds = [];
    private int currentPosition = -1;

    // Songs of the entries, loaded (and then watched) by id.
    private readonly Dictionary<int, RemoteSong> songs = new();
    private readonly HashSet<int> loadingSongs = new();
    private volatile RemoteSong[] watchedSongs = [];

    private bool scrolledToCurrent;

    // Width of the rows' number column: the widest number shown.
    private float numberColumn;

    public QueueList() {
        InternalChild = scroll = new QueueScroll
        {
            RelativeSizeAxes = Axes.Both,
            Child = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                // The scrollbar's room, so it never covers the rows.
                Padding = new MarginPadding { Vertical = list_padding, Right = QueueScroll.SCROLLBAR_WIDTH },
                Children = [
                    rows = new FillFlowContainer<QueueRow>
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                    },
                    dropLine = new DropLine(),
                ],
            },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        selectedPlayer.BindTo(pamello.SelectedPlayer);
        selectedPlayer.BindValueChanged(_ => Schedule(updateState));
        watch = pamello.Watch(() => Schedule(updateState), () => [pamello.SelectedPlayer.Value, ..watchedSongs]);

        if (textDrop != null) textDrop.TextDropped += onTextDropped;

        updateState();
    }

    // --- server state ---

    private void updateState() {
        var queue = selectedPlayer.Value?.Queue;
        int[] ids = queue?.Entries?.Select(e => e.Song.Id).ToArray() ?? [];
        int position = queue?.Position ?? -1;

        // What a gesture in progress refers to has moved: let it go rather than act on the wrong entry.
        // The selection refers to entries by position too: start over when they change.
        if (!ids.SequenceEqual(entryIds)) {
            cancelGesture();
            clearSelection();
        }

        bool positionChanged = position != currentPosition;
        entryIds = ids;
        currentPosition = position;

        // Keep only the songs still in the queue (and watch just those), load the ones missing.
        foreach (int id in songs.Keys.Where(id => !ids.Contains(id)).ToArray()) songs.Remove(id);
        watchedSongs = songs.Values.ToArray();
        loadMissingSongs(ids);

        while (rows.Count < ids.Length) rows.Add(new QueueRow { NumberColumn = numberColumn, SelectMode = selecting });
        while (rows.Count > ids.Length) rows.Remove(rows[^1], true);

        for (int i = 0; i < ids.Length; i++)
            rows[i].Show(i, songs.GetValueOrDefault(ids[i]), i == position);

        // Bring the entry being played into view: when first shown, and when it changes (unless the list is in use).
        if (ids.Length > 0 && position >= 0 && position < ids.Length && (!scrolledToCurrent || positionChanged) && gesture == Gesture.None) {
            var row = rows[position];
            bool animate = scrolledToCurrent;
            scrolledToCurrent = true;
            // After the rows' layout is updated, so the scroll extent includes them.
            ScheduleAfterChildren(() => scroll.ScrollToCentre(row, animate));
        }
    }

    private void loadMissingSongs(IEnumerable<int> ids) {
        int[] missing = ids.Where(id => id != 0 && !songs.ContainsKey(id) && !loadingSongs.Contains(id)).Distinct().ToArray();
        if (missing.Length == 0) return;

        loadingSongs.UnionWith(missing);

        // One request for all of them: song ids separated by commas is a PEQL query for those songs.
        pamello.Client.Songs.GetAsync(string.Join(",", missing)).ContinueWith(t => Schedule(() => {
            loadingSongs.ExceptWith(missing);

            if (t.IsCompletedSuccessfully && t.Result != null) {
                foreach (var song in t.Result.Where(s => s != null && entryIds.Contains(s.Id)))
                    songs[song.Id] = song;
            }
            else {
                Logger.Error(t.Exception, "Pamello: couldn't load queue songs");
            }

            updateState();
        }));
    }

    // --- commands (sent and forgotten: what happens shows up as a server update) ---

    private void goTo(QueueRow row) {
        // Already playing it.
        if (row.Index == currentPosition) return;

        // GoTo takes positions counted from 1 (unlike the queue's Position, which counts from 0).
        send("PlayerQueueGoTo", () => pamello.Client.Commands.PlayerQueueGoTo((row.Index + 1).ToString(), false));
    }

    private void openSongInfo(QueueRow row) {
        if (pages?.CurrentPage is MainPage && row.Song is { } song)
            pages.Open(new SongInfoPage(song));
    }

    private void replaceQueue(IEnumerable<string> songs) => QueueEdits.Replace(pamello, songs);

    private static async void send(string name, Func<Task> command) {
        try {
            await command();
        }
        catch (Exception e) {
            Logger.Error(e, $"Pamello: {name} failed");
        }
    }

    // --- gestures ---

    private enum Gesture
    {
        None,

        /// <summary>Down, not moved yet: a tap if let go now, a hold if kept still.</summary>
        Pressed,
        Scrolling,

        /// <summary>Moving an entry.</summary>
        Dragging,

        /// <summary>Held on a cover (which selected the entry); nothing more until it's let go.</summary>
        HeldCover,

        /// <summary>Holding the scrollbar's thumb.</summary>
        Thumb,
    }

    private Gesture gesture;

    // What's doing it: the mouse, or one specific touch.
    private TouchSource? activeTouch;
    private bool mouseDown;

    private Vector2 downPosition; // screen space
    private Vector2 pointerPosition; // screen space
    private double downTime;
    private QueueRow downRow;
    private bool downOnCover;

    private void pointerDown(Vector2 position) {
        downPosition = pointerPosition = position;

        if (scroll.IsOverThumb(position)) {
            gesture = Gesture.Thumb;
            scroll.GrabThumb(position);
            return;
        }

        gesture = Gesture.Pressed;
        downTime = Time.Current;
        downRow = rowAt(position);
        downOnCover = downRow?.IsOverCover(position) == true;
        if (downRow != null && !downOnCover) downRow.Pressed = true;

        // Catch the list if it's still moving.
        scroll.Halt();
    }

    private void pointerMove(Vector2 position) {
        pointerPosition = position;

        switch (gesture) {
            case Gesture.Pressed:
                if (Vector2.Distance(ToLocalSpace(position), ToLocalSpace(downPosition)) > move_slop) {
                    gesture = Gesture.Scrolling;
                    releaseRow();
                    // From where the finger went down, so the list stays under it.
                    scroll.BeginDrag(downPosition);
                    scroll.DragTo(position);
                }

                break;

            case Gesture.Scrolling:
                scroll.DragTo(position);
                break;

            case Gesture.Thumb:
                scroll.DragThumbTo(position);
                break;
        }
    }

    private void pointerUp(Vector2 position) {
        pointerPosition = position;

        switch (gesture) {
            // While selecting, a tap anywhere on an entry (un)selects it.
            case Gesture.Pressed when downRow != null && selecting:
                setSelected(downRow, !downRow.Selected);
                break;

            case Gesture.Pressed when downRow != null:
                if (downOnCover)
                    openSongInfo(downRow);
                else
                    goTo(downRow);
                break;

            case Gesture.Scrolling:
                scroll.EndDrag();
                break;

            case Gesture.Dragging:
                dropEntry(position);
                break;

            case Gesture.Thumb:
                scroll.ReleaseThumb();
                break;
        }

        endGesture();
    }

    // --- selection ---

    /// <summary>Some entries are selected: the covers show checkboxes, and taps (un)select instead of going to entries.</summary>
    private bool selecting;

    private void setSelected(QueueRow row, bool selected) {
        row.Selected = selected;
        updateSelecting();
    }

    private void clearSelection() {
        foreach (var row in rows) row.Selected = false;
        updateSelecting();
    }

    /// <summary>Selecting lasts while anything is selected; unselecting the last entry leaves it.</summary>
    private void updateSelecting() {
        bool any = rows.Any(r => r.Selected);
        AllSelected.Value = rows.Count > 0 && rows.All(r => r.Selected);

        if (any == selecting) return;

        selecting = any;
        Selecting.Value = any;
        foreach (var row in rows) row.SelectMode = selecting;
    }

    /// <summary>Entries are being selected (for the selection actions to show).</summary>
    public readonly BindableBool Selecting = new BindableBool();

    /// <summary>Every entry is selected.</summary>
    public readonly BindableBool AllSelected = new BindableBool();

    /// <summary>Selects every entry, or, if they all are already, none (which ends selecting).</summary>
    public void ToggleSelectAll() {
        bool select = !AllSelected.Value;
        foreach (var row in rows) row.Selected = select;
        updateSelecting();
    }

    /// <summary>Asks the server to drop the selected entries from the queue (the rest stay in order).</summary>
    public void DeleteSelected() {
        if (!selecting || selectedPlayer.Value == null) return;

        var remaining = rows.Where(r => !r.Selected).Select(r => entryIds[r.Index].ToString()).ToList();

        if (remaining.Count == 0)
            send("PlayerQueueClear", () => pamello.Client.Commands.PlayerQueueClear());
        else
            replaceQueue(remaining);
    }

    private void cancelGesture() {
        if (gesture == Gesture.Dragging || gesture == Gesture.Pressed || gesture == Gesture.HeldCover)
            endGesture();
    }

    private void endGesture() {
        releaseRow();
        gesture = Gesture.None;
        downRow = null;
        dropLine.Hide();
    }

    private void releaseRow() {
        foreach (var row in draggedRows) row.Grabbed = false;
        draggedRows.Clear();

        if (downRow == null) return;

        downRow.Pressed = false;
        downRow.Grabbed = false;
    }

    /// <summary>The entries being moved: the held one, or, if it's selected, every selected one.</summary>
    private readonly List<QueueRow> draggedRows = new();

    protected override void Update() {
        base.Update();

        // Kept still long enough: a hold.
        if (gesture == Gesture.Pressed && Time.Current - downTime >= hold_duration) {
            if (downRow == null) {
                // Held on empty space: only scrolling is left.
                gesture = Gesture.Scrolling;
                scroll.BeginDrag(pointerPosition);
            }
            else if (downOnCover) {
                // Holding a cover selects its entry (starting selection if it wasn't on).
                gesture = Gesture.HeldCover;
                setSelected(downRow, true);
            }
            else {
                gesture = Gesture.Dragging;
                downRow.Pressed = false;

                draggedRows.AddRange(selecting && downRow.Selected ? rows.Where(r => r.Selected) : [downRow]);
                foreach (var row in draggedRows) row.Grabbed = true;
            }
        }

        // Moving an entry, or text from another app over the list: show where it would go.
        bool externalDrag = gesture == Gesture.None && AcceptsDrops && textDrop?.IsDragging == true
                            && ReceivePositionalInputAt(textDrop.DragPosition);

        if (gesture == Gesture.Dragging || externalDrag) {
            var position = gesture == Gesture.Dragging ? pointerPosition : textDrop!.DragPosition;
            scrollAtEdge(position);
            dropLine.ShowAt(slotAt(position) * QueueRow.HEIGHT);
        }
        else {
            dropLine.Hide();
        }
    }

    protected override void UpdateAfterChildren() {
        base.UpdateAfterChildren();

        // Line the numbers up to the widest one (they're measured once laid out).
        float widest = rows.Count == 0 ? 0 : rows.Max(r => r.NumberWidth);
        if (widest == numberColumn) return;

        numberColumn = widest;
        foreach (var row in rows) row.NumberColumn = widest;
    }

    // --- scrolling ---

    /// <summary>While dragging near the top or bottom edge, scroll that way (faster the closer to the edge).</summary>
    private void scrollAtEdge(Vector2 position) {
        float y = scroll.ToLocalSpace(position).Y;
        float height = scroll.DrawHeight;

        float speed = 0;
        if (y < edge_zone) speed = -edge_scroll_speed * Math.Min(1, (edge_zone - y) / edge_zone);
        else if (y > height - edge_zone) speed = edge_scroll_speed * Math.Min(1, (y - (height - edge_zone)) / edge_zone);

        if (speed == 0) return;

        double target = Math.Clamp(scroll.Current + speed * Time.Elapsed / 1000, 0, scroll.ScrollableExtent);
        scroll.ScrollTo(target, false);
    }

    // --- dropping ---

    private QueueRow rowAt(Vector2 screenSpacePosition) => rows.FirstOrDefault(r => r.ReceivePositionalInputAt(screenSpacePosition));

    /// <summary>Where something dropped at a screen-space position would go: before entry n (n = count: at the end).</summary>
    private int slotAt(Vector2 screenSpacePosition) {
        float y = rows.ToLocalSpace(screenSpacePosition).Y;
        return Math.Clamp((int)MathF.Floor(y / QueueRow.HEIGHT + 0.5f), 0, entryIds.Length);
    }

    private void dropEntry(Vector2 position) {
        // Let go well away from the list: never mind.
        if (!isNear(position)) return;

        int slot = slotAt(position);
        var moving = draggedRows.Select(r => r.Index).Order().ToList();
        if (moving.Count == 0) return;

        // The moved entries go there together, in their order; the others keep theirs.
        var order = entryIds.Where((_, i) => !moving.Contains(i)).Select(id => id.ToString()).ToList();
        int insertAt = slot - moving.Count(i => i < slot);
        order.InsertRange(insertAt, moving.Select(i => entryIds[i].ToString()));

        // Dropped right where they were.
        if (order.SequenceEqual(entryIds.Select(id => id.ToString()))) return;

        replaceQueue(order);
    }

    private void onTextDropped(string text, Vector2 position) {
        if (!AcceptsDrops || gesture != Gesture.None || selectedPlayer.Value == null || !ReceivePositionalInputAt(position)) return;

        var queries = QueueEdits.DroppedQueries(text);
        if (queries.Length == 0) return;

        var order = entryIds.Select(id => id.ToString()).ToList();
        order.InsertRange(slotAt(position), queries);
        replaceQueue(order);
    }

    private bool isNear(Vector2 screenSpacePosition) {
        var local = ToLocalSpace(screenSpacePosition);
        const float margin = 20;
        return local.X >= -margin && local.X <= DrawWidth + margin && local.Y >= -margin && local.Y <= DrawHeight + margin;
    }

    // --- mouse ---

    protected override bool OnMouseDown(MouseDownEvent e) {
        if (e.Button != MouseButton.Left || gesture != Gesture.None) return false;

        mouseDown = true;
        pointerDown(e.ScreenSpaceMouseDownPosition);
        return true;
    }

    // Taking the drag keeps mouse moves coming even outside the list.
    protected override bool OnDragStart(DragStartEvent e) => mouseDown;

    protected override void OnDrag(DragEvent e) {
        if (mouseDown) pointerMove(e.ScreenSpaceMousePosition);
    }

    protected override void OnMouseUp(MouseUpEvent e) {
        if (e.Button != MouseButton.Left || !mouseDown) return;

        mouseDown = false;
        pointerUp(e.ScreenSpaceMousePosition);
    }

    // --- touch ---

    protected override bool OnTouchDown(TouchDownEvent e) {
        if (gesture != Gesture.None) return false;

        activeTouch = e.Touch.Source;
        pointerDown(e.ScreenSpaceTouchDownPosition);
        return true;
    }

    protected override void OnTouchMove(TouchMoveEvent e) {
        if (e.Touch.Source == activeTouch) pointerMove(e.ScreenSpaceTouch.Position);
    }

    protected override void OnTouchUp(TouchUpEvent e) {
        if (e.Touch.Source != activeTouch) return;

        activeTouch = null;
        pointerUp(e.ScreenSpaceTouch.Position);
    }

    protected override void Dispose(bool isDisposing) {
        watch?.Dispose();
        if (textDrop != null) textDrop.TextDropped -= onTextDropped;
        base.Dispose(isDisposing);
    }

    /// <summary>Where a dragged entry or text would go: an accent line between rows, as thick as the time slider.</summary>
    private partial class DropLine : CompositeDrawable
    {
        private const float thickness = 4;
        private const double move_duration = 150;

        private readonly Bindable<Colour4> accent = new Bindable<Colour4>();
        private readonly Box fill;
        private bool shown;

        public DropLine() {
            RelativeSizeAxes = Axes.X;
            Height = thickness;
            Origin = Anchor.CentreLeft;
            Alpha = 0;

            InternalChild = new CircularContainer
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Child = fill = new Box { RelativeSizeAxes = Axes.Both },
            };
        }

        [BackgroundDependencyLoader]
        private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);

        protected override void LoadComplete() {
            base.LoadComplete();
            accent.BindValueChanged(c => fill.FadeColour(c.NewValue, PlayerTheme.TRANSITION_DURATION), true);
        }

        /// <summary>Shows the line at <paramref name="y"/> (in the rows' space): appears there, then follows.</summary>
        public void ShowAt(float y) {
            if (!shown) {
                shown = true;
                this.MoveToY(y);
                this.FadeIn(move_duration, Easing.OutQuint);
            }
            else if (y != targetY) {
                this.MoveToY(y, move_duration, Easing.OutQuint);
            }

            targetY = y;
        }

        private float targetY;

        public new void Hide() {
            if (!shown) return;

            shown = false;
            this.FadeOut(move_duration, Easing.OutQuint);
        }
    }
}
