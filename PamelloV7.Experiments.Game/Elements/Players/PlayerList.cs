using System;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osuTK;
using osuTK.Input;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Queue;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Players;

/// <summary>
/// The server's players, in the queue list's style. Tap a player to select it, tap the selected one to deselect it;
/// swipe to scroll (the mouse wheel and mouse drags too). Each player shown is watched, so its changes show right away;
/// the list of players itself has no update events, so it's read again when shown, every few seconds while shown,
/// and after <see cref="Refresh"/> (e.g. a player was created). Selecting only asks the server: the selected player
/// changes here when the server reports it.
/// </summary>
public partial class PlayerList : CompositeDrawable
{
    /// <summary>Moving further than this (layout units) makes a press a scroll.</summary>
    private const float move_slop = 6;

    private const float list_padding = 4;

    /// <summary>Space between the top of the list and the first player's square (for spacing what's above it).</summary>
    public const float TOP_INSET = list_padding + QueueRow.COVER_INSET;

    /// <summary>How often the list of players is read again while it's shown.</summary>
    private const double refresh_interval = 3000;

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly BindableBool authorized = new BindableBool();
    private PamelloWatch watch;

    private readonly QueueScroll scroll;
    private readonly FillFlowContainer<PlayerRow> rows;

    private volatile RemotePlayer[] players = [];
    private bool loading;
    private double lastRefresh = double.MinValue;

    /// <summary>Whether it's on screen (its tab is shown): only then is the list of players kept up to date.</summary>
    public bool Shown {
        get => shown;
        set {
            if (shown == value) return;

            shown = value;
            if (shown) Refresh();
        }
    }

    private bool shown;

    public PlayerList() {
        InternalChild = scroll = new QueueScroll
        {
            RelativeSizeAxes = Axes.Both,
            Child = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                // The scrollbar's room, so it never covers the rows.
                Padding = new MarginPadding { Vertical = list_padding, Right = QueueScroll.SCROLLBAR_WIDTH },
                Child = rows = new FillFlowContainer<PlayerRow>
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                },
            },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        selectedPlayer.BindTo(pamello.SelectedPlayer);
        selectedPlayer.BindValueChanged(_ => Schedule(updateRows));

        authorized.BindTo(pamello.IsAuthorized);
        authorized.BindValueChanged(_ => Schedule(Refresh));

        watch = pamello.Watch(() => Schedule(updateRows), () => [..players]);

        Refresh();
    }

    protected override void Update() {
        base.Update();

        if (shown && Time.Current - lastRefresh >= refresh_interval) Refresh();
    }

    // --- server state ---

    /// <summary>Reads the list of players from the server again.</summary>
    public void Refresh() {
        lastRefresh = Time.Current;

        if (loading || !pamello.IsAuthorized.Value) return;

        loading = true;

        pamello.Client.Players.GetAsync("all").ContinueWith(t => Schedule(() => {
            loading = false;

            if (t.IsCompletedSuccessfully && t.Result != null)
                players = t.Result.Where(p => p != null && !p.IsDeleted).OrderBy(p => p.Id).ToArray();
            else
                Logger.Log($"Pamello: couldn't load the players ({t.Exception?.InnerException?.Message})");

            updateRows();
        }));
    }

    private void updateRows() {
        var shownPlayers = players;
        int selectedId = pamello.SelectedPlayer.Value?.Id ?? 0;

        // What a press refers to has moved: let it go rather than act on the wrong player.
        if (rows.Count != shownPlayers.Length || rows.Where((r, i) => r.Player != shownPlayers[i]).Any())
            cancelGesture();

        while (rows.Count < shownPlayers.Length) rows.Add(new PlayerRow());
        while (rows.Count > shownPlayers.Length) rows.Remove(rows[^1], true);

        for (int i = 0; i < shownPlayers.Length; i++)
            rows[i].Show(shownPlayers[i], shownPlayers[i].Id == selectedId);
    }

    // --- commands (sent and forgotten: what happens shows up as a server update) ---

    private void toggleSelected(PlayerRow row) {
        bool selected = row.Player.Id == pamello.SelectedPlayer.Value?.Id;

        // No player has id 0, so selecting it selects none.
        string player = selected ? "0" : row.Player.Id.ToString();
        send(() => pamello.Client.Commands.ExecuteCommandPathAsync($"PlayerSelect?player={player}"));
    }

    private static async void send(Func<Task> command) {
        try {
            await command();
        }
        catch (Exception e) {
            Logger.Error(e, "Pamello: PlayerSelect failed");
        }
    }

    // --- gestures ---

    private enum Gesture
    {
        None,

        /// <summary>Down, not moved yet: a tap if let go now.</summary>
        Pressed,
        Scrolling,

        /// <summary>Holding the scrollbar's thumb.</summary>
        Thumb,
    }

    private Gesture gesture;

    // What's doing it: the mouse, or one specific touch.
    private TouchSource? activeTouch;
    private bool mouseDown;

    private Vector2 downPosition; // screen space
    private PlayerRow downRow;

    private PlayerRow rowAt(Vector2 screenSpacePosition) => rows.FirstOrDefault(r => r.ReceivePositionalInputAt(screenSpacePosition));

    private void pointerDown(Vector2 position) {
        downPosition = position;

        if (scroll.IsOverThumb(position)) {
            gesture = Gesture.Thumb;
            scroll.GrabThumb(position);
            return;
        }

        gesture = Gesture.Pressed;
        downRow = rowAt(position);
        if (downRow != null) downRow.Pressed = true;

        // Catch the list if it's still moving.
        scroll.Halt();
    }

    private void pointerMove(Vector2 position) {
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
        switch (gesture) {
            case Gesture.Pressed when downRow != null && rowAt(position) == downRow:
                toggleSelected(downRow);
                break;

            case Gesture.Scrolling:
                scroll.EndDrag();
                break;

            case Gesture.Thumb:
                scroll.ReleaseThumb();
                break;
        }

        endGesture();
    }

    private void releaseRow() {
        if (downRow != null) downRow.Pressed = false;
        downRow = null;
    }

    private void cancelGesture() {
        switch (gesture) {
            case Gesture.Scrolling:
                scroll.EndDrag();
                break;

            case Gesture.Thumb:
                scroll.ReleaseThumb();
                break;
        }

        endGesture();
    }

    private void endGesture() {
        releaseRow();
        gesture = Gesture.None;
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
        base.Dispose(isDisposing);
    }
}
