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

    // --- scrollbar ---

    protected override ScrollbarContainer CreateScrollbar(Direction direction) => new SlimScrollbar(direction);

    /// <summary>A slim pill (osu!'s song list's, in the player's greys), wider and lighter while hovered or dragged.</summary>
    private partial class SlimScrollbar : ScrollbarContainer
    {
        private const float width = 3;
        private const float expanded_width = 6;
        private const double transition_duration = 150;

        private readonly Box box;

        protected override float MinimumDimSize => expanded_width * 3;

        public SlimScrollbar(Direction direction)
            : base(direction) {
            Size = new Vector2(expanded_width);
            // Centred in the list's scrollbar gutter.
            Margin = new MarginPadding { Right = (QueueList.SCROLLBAR_GUTTER - expanded_width) / 2 };

            Child = new CircularContainer
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                RelativeSizeAxes = Axes.Both,
                Width = width / expanded_width,
                Masking = true,
                Child = box = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = PlayerColours.Track,
                },
            };
        }

        public override void ResizeTo(float val, int duration = 0, Easing easing = Easing.None) =>
            this.ResizeTo(new Vector2(expanded_width) { [(int)ScrollDirection] = val }, duration, easing);

        protected override bool OnHover(HoverEvent e) {
            updateState();
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e) => updateState();

        protected override bool OnDragStart(DragStartEvent e) {
            bool started = base.OnDragStart(e);
            updateState();
            return started;
        }

        protected override void OnDragEnd(DragEndEvent e) {
            base.OnDragEnd(e);
            updateState();
        }

        private void updateState() {
            bool active = IsHovered || IsDragged;

            box.FadeColour(active ? PlayerColours.TextSecondary : PlayerColours.Track, transition_duration, Easing.OutQuint);
            box.Parent!.ResizeWidthTo(active ? 1 : width / expanded_width, transition_duration, Easing.OutQuint);
        }
    }
}
