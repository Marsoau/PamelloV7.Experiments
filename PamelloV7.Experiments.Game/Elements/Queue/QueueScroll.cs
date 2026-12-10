using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osuTK;
using osuTK.Input;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Elements.Queue;

/// <summary>
/// The queue's scroll container, behaving like osu!'s song select carousel (minus the carousel shape):
/// <list type="bullet">
/// <item>Dragging moves the list 1:1, at half speed past either end (it springs back when let go); letting go mid-swipe
/// flings it, easing out; a drag that stopped before letting go doesn't fling. Pressing catches a moving list.
/// This is osu!framework's own drag scrolling, run from <see cref="QueueList"/>'s gestures (<see cref="BeginDrag"/>,
/// <see cref="DragTo"/>, <see cref="EndDrag"/>), so touch gets it too and holds can still pick entries up.</item>
/// <item>Mouse wheel: smooth, as in osu!.</item>
/// <item>Right mouse button held: absolute scrolling, the list follows the pointer's height (osu!'s song list does this).</item>
/// <item>A slim scrollbar on the right that widens while hovered or dragged.</item>
/// </list>
/// </summary>
public partial class QueueScroll : ScrollContainer<Drawable>
{
    /// <summary>How softly absolute (right button) scrolling follows the pointer. osu!'s value.</summary>
    private const double distance_decay_absolute = 0.02;

    private bool dragging;
    private bool absoluteScrolling;

    protected override bool IsDragging => base.IsDragging || dragging || absoluteScrolling;

    public QueueScroll() {
        ScrollbarOverlapsContent = true;
    }

    // --- drag scrolling, driven by the list (a copy of osu!framework's, which only runs for mouse drags) ---

    private double lastDragTime;
    private double averageDragTime;
    private double averageDragDelta;
    private Vector2 lastDragPosition;

    /// <summary>A press: stop wherever the list is right now (catches a fling or a spring-back mid-way).</summary>
    public void Halt() => ScrollTo(Current, false);

    /// <summary>Starts dragging the list, with the pointer at <paramref name="screenSpacePosition"/>.</summary>
    public void BeginDrag(Vector2 screenSpacePosition) {
        Halt();

        dragging = true;
        lastDragTime = Time.Current;
        averageDragTime = averageDragDelta = 0;
        lastDragPosition = screenSpacePosition;
    }

    /// <summary>The pointer moved to <paramref name="screenSpacePosition"/>: the list moves with it.</summary>
    public void DragTo(Vector2 screenSpacePosition) {
        if (!dragging) return;

        float delta = ToLocalSpace(screenSpacePosition).Y - ToLocalSpace(lastDragPosition).Y;
        lastDragPosition = screenSpacePosition;

        // Sliding averages of the time between moves and of their distance, more recent moves weighing more.
        double currentTime = Time.Current;
        double timeDelta = currentTime - lastDragTime;
        double decay = Math.Pow(0.95, timeDelta);

        averageDragTime = averageDragTime * decay + timeDelta;
        averageDragDelta = averageDragDelta * decay - delta;

        lastDragTime = currentTime;

        // Past either end it moves at half the pointer's speed, so it can be felt.
        double offset = -delta;
        double clampedOffset = Clamp(Target + offset) - Clamp(Target);
        offset = clampedOffset + (offset - clampedOffset) / 2;

        OnUserScroll(Target + offset, false);
    }

    /// <summary>Let go: fling on with the drag's speed (unless it had stopped), or spring back from past an end.</summary>
    public void EndDrag() {
        if (!dragging) return;

        dragging = false;

        if (averageDragTime <= 0) return;

        double velocity = averageDragDelta / averageDragTime;

        // Held still before letting go: no fling.
        const double velocity_cutoff = 0.1;
        if (Math.Abs(Math.Pow(0.95, Time.Current - lastDragTime) * velocity) < velocity_cutoff)
            velocity = 0;

        // The distance the eased scroll covers, for it to start at the drag's speed.
        double distance = velocity / (1 - Math.Exp(-DistanceDecayDrag));
        OnUserScroll(Target + distance, true, DistanceDecayDrag);
    }

    /// <summary>Drags (and taps / holds) are the list's; the container itself only takes the wheel and the right button.</summary>
    protected override bool OnDragStart(DragStartEvent e) => false;

    // --- absolute scrolling (right mouse button) ---

    protected override bool OnMouseDown(MouseDownEvent e) {
        if (e.Button != MouseButton.Right) return false;

        absoluteScrolling = true;
        scrollToAbsolutePosition(e.ScreenSpaceMousePosition);
        return true;
    }

    protected override bool OnMouseMove(MouseMoveEvent e) {
        if (absoluteScrolling) scrollToAbsolutePosition(e.ScreenSpaceMousePosition);
        return base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseUpEvent e) {
        if (e.Button == MouseButton.Right) absoluteScrolling = false;
        base.OnMouseUp(e);
    }

    /// <summary>Puts the scrollbar's middle at the pointer's height (as osu! does).</summary>
    private void scrollToAbsolutePosition(Vector2 screenSpacePosition) {
        float fromScrollbarPosition = FromScrollbarPosition(ToLocalSpace(screenSpacePosition).Y);
        float scrollbarCentreOffset = FromScrollbarPosition(Scrollbar.DrawHeight) * 0.5f;

        OnUserScroll(Clamp(fromScrollbarPosition - scrollbarCentreOffset), true, distance_decay_absolute);
    }

    // --- scrolling to an entry ---

    /// <summary>Scrolls so <paramref name="d"/> is in the middle (as far as the list allows), like osu! does with the selection.</summary>
    public void ScrollToCentre(Drawable d, bool animated = true) {
        double centre = GetChildPosInContent(d) + d.DrawHeight / 2;
        ScrollTo(Clamp(centre - DisplayableContent / 2), animated);
    }

    // --- scrollbar (Figma "Scrallbar") ---

    /// <summary>Width the scrollbar takes at the right, its padding included. The content should leave this free.</summary>
    public const float SCROLLBAR_WIDTH = scrollbar_padding * 2 + thumb_width;

    private const float scrollbar_padding = 8;
    private const float scrollbar_vertical_padding = 10;
    private const float thumb_width = 8;
    private const float track_width = 4;

    /// <summary>The scrollbar's colours (<see cref="ScrollbarColours.Dark"/> by default).</summary>
    public ScrollbarColours Colours { get; init; } = ScrollbarColours.Dark;

    private Drawable track;

    private Thumb thumb => (Thumb)Scrollbar;

    protected override ScrollbarContainer CreateScrollbar(Direction direction) => new Thumb(direction);

    protected override void LoadComplete() {
        base.LoadComplete();

        thumb.Colours = Colours;

        // The thin track the thumb runs along, behind it (and only there when the thumb is).
        AddInternal(track = new Container
        {
            Anchor = Anchor.TopRight,
            Origin = Anchor.TopCentre,
            RelativeSizeAxes = Axes.Y,
            Width = track_width,
            X = -(scrollbar_padding + thumb_width / 2),
            Padding = new MarginPadding { Vertical = scrollbar_vertical_padding },
            Depth = float.MaxValue,
            Child = new CircularContainer
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Colours.Track,
                },
            },
        });
    }

    protected override void UpdateAfterChildren() {
        base.UpdateAfterChildren();

        if (track != null) track.Alpha = Scrollbar.Alpha;

        // Pulled past an end: the thumb squashes against that end, by half as much as the list is pulled
        // (enough to feel; a full-length squash flattened it to a dot on an ordinary pull).
        const float squash_ratio = 0.5f;
        double overscroll = Current < 0 ? -Current : Current > ScrollableExtent ? Current - ScrollableExtent : 0;
        thumb.Squash((float)overscroll * squash_ratio, atEnd: Current > 0);
    }

    // --- grabbing the thumb by touch (the mouse grabs it the framework's way) ---

    private float thumbGrabOffset;
    private bool thumbGrabbed;

    /// <summary>
    /// Whether a touch at a screen-space position takes the thumb: anywhere across the scrollbar's width,
    /// along the thumb (a bit beyond its ends too, since it's small for a finger).
    /// </summary>
    public bool IsOverThumb(Vector2 screenSpacePosition) {
        if (Scrollbar.Alpha <= 0) return false;

        var local = ToLocalSpace(screenSpacePosition);
        const float leeway = 8;

        return local.X >= DrawWidth - SCROLLBAR_WIDTH && local.X <= DrawWidth
               && local.Y >= Scrollbar.Y - leeway && local.Y <= Scrollbar.Y + Scrollbar.DrawHeight + leeway;
    }

    public void GrabThumb(Vector2 screenSpacePosition) {
        Halt();
        thumbGrabbed = true;
        thumbGrabOffset = ToLocalSpace(screenSpacePosition).Y - Scrollbar.Y;
        thumb.Grabbed = true;
    }

    public void DragThumbTo(Vector2 screenSpacePosition) {
        if (!thumbGrabbed) return;

        OnUserScroll(Clamp(FromScrollbarPosition(ToLocalSpace(screenSpacePosition).Y - thumbGrabOffset)), false);
    }

    public void ReleaseThumb() {
        thumbGrabbed = false;
        thumb.Grabbed = false;
    }

    // The thumb moves within the vertical padding (like osu!'s song list's scrollbar), and stays in the track past either end.

    protected override float ToScrollbarPosition(double scrollPosition) {
        if (ScrollableExtent <= 0) return scrollbar_vertical_padding;

        double fraction = Math.Clamp(scrollPosition / ScrollableExtent, 0, 1);
        return (float)(scrollbar_vertical_padding + (ScrollbarMovementExtent - scrollbar_vertical_padding * 2) * fraction);
    }

    protected override float FromScrollbarPosition(float scrollbarPosition) {
        double movement = ScrollbarMovementExtent - scrollbar_vertical_padding * 2;
        if (movement <= 0) return 0;

        return (float)(ScrollableExtent * ((scrollbarPosition - scrollbar_vertical_padding) / movement));
    }

    /// <summary>The scrollbar's thumb: an 8 wide pill over the 4 wide track, lighter while hovered or held.</summary>
    private partial class Thumb : ScrollbarContainer
    {
        private const double transition_duration = 150;

        private readonly Container pill;
        private readonly Box box;

        private ScrollbarColours colours = ScrollbarColours.Dark;
        private bool grabbed;

        protected override float MinimumDimSize => thumb_width * 3;

        public ScrollbarColours Colours {
            set {
                colours = value;
                updateState(0);
            }
        }

        /// <summary>Held by a finger (the mouse counts through <see cref="Drawable.IsDragged"/>).</summary>
        public bool Grabbed {
            set {
                grabbed = value;
                updateState(transition_duration);
            }
        }

        public Thumb(Direction direction)
            : base(direction) {
            Anchor = Anchor.TopRight;
            Origin = Anchor.TopRight;
            Width = thumb_width;
            Margin = new MarginPadding { Right = scrollbar_padding };

            Child = pill = new CircularContainer
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Child = box = new Box { RelativeSizeAxes = Axes.Both },
            };
        }

        /// <summary>The framework sizes the thumb relative to the whole height; it runs within the padding, so scale it to that.</summary>
        public override void ResizeTo(float val, int duration = 0, Easing easing = Easing.None) {
            float height = Parent?.DrawHeight ?? 0;
            float available = height > 0 ? (height - scrollbar_vertical_padding * 2) / height : 1;

            this.ResizeHeightTo(val * available, duration, easing);
        }

        /// <summary>Shortens the visible pill by <paramref name="amount"/>, keeping it against the top or bottom (down to a dot).</summary>
        public void Squash(float amount, bool atEnd) {
            float height = DrawHeight;
            if (height <= 0) return;

            pill.Anchor = pill.Origin = atEnd ? Anchor.BottomCentre : Anchor.TopCentre;
            pill.Height = Math.Clamp((height - amount) / height, Math.Min(thumb_width / height, 1), 1);
        }

        protected override bool OnHover(HoverEvent e) {
            updateState(transition_duration);
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e) => updateState(transition_duration);

        protected override bool OnDragStart(DragStartEvent e) {
            bool started = base.OnDragStart(e);
            updateState(transition_duration);
            return started;
        }

        protected override void OnDragEnd(DragEndEvent e) {
            base.OnDragEnd(e);
            updateState(transition_duration);
        }

        private void updateState(double duration) =>
            box.FadeColour(IsHovered || IsDragged || grabbed ? colours.Hover : colours.Thumb, duration, Easing.OutQuint);
    }
}

/// <summary>Colour sets for <see cref="QueueScroll"/>'s scrollbar.</summary>
public sealed record ScrollbarColours(Colour4 Track, Colour4 Thumb, Colour4 Hover)
{
    /// <summary>The Figma design's greys (Black 4 track, Black 6 thumb), as lifted in <see cref="PlayerColours"/>.</summary>
    public static readonly ScrollbarColours MediumLight = new(PlayerColours.Raised, PlayerColours.Track, PlayerColours.TextInactive);

    /// <summary>Darker: the track like an off toggle, the thumb like the player card behind the timeline, hovered like a toggle.</summary>
    public static readonly ScrollbarColours Dark = new(PlayerColours.Inset, PlayerColours.Card, PlayerColours.InsetHover);
}