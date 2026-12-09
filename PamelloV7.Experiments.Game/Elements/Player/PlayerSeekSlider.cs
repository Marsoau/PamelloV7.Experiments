using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osuTK;
using osuTK.Input;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Time Slider Container": padding 8 around a 4px track, played part and a 20x8 knob.
/// Only displays what it's given and reports what the user asks for; it never seeks by itself.
/// Pressing anywhere on it starts a scrub: the knob jumps under the pointer and follows it (<see cref="DragMoved"/>);
/// releasing asks to seek there (<see cref="SeekRequested"/>), so a plain tap seeks to the tapped point.
/// Dragging out of bounds lets go at once, as a cancelled scrub (<see cref="DragCancelled"/>).
/// Mouse and touch are handled separately: touch can't rely on touch-to-mouse emulation (the window is never active).
/// </summary>
public partial class PlayerSeekSlider : CompositeDrawable
{
    private const double move_duration = 750;
    private const float knob_width = 20;
    private const float knob_height = 8;

    /// <summary>How far outside the slider a scrub may go before it's let go (cancelled).</summary>
    private const float cancel_margin = 10;

    /// <summary>Asks to seek to this progress (0..1).</summary>
    public event Action<float> SeekRequested;

    /// <summary>Scrubbing; progress (0..1) under the pointer.</summary>
    public event Action<float> DragMoved;

    /// <summary>A scrub ended without seeking.</summary>
    public event Action DragCancelled;

    public bool IsDragging { get; private set; }

    /// <summary>Whether it takes input (e.g. not without a song). Disabling it drops a scrub in progress.</summary>
    public bool Enabled {
        get => enabled;
        set {
            enabled = value;

            if (!enabled && IsDragging) {
                stopDrag();
                DragCancelled?.Invoke();
            }
        }
    }

    private bool enabled = true;

    private readonly Container bar;
    private readonly Container played;
    private readonly Knob knob;

    private float displayedTarget = -1;

    // What's scrubbing: the mouse, or one specific touch.
    private TouchSource? activeTouch;
    private bool mouseScrubbing;

    public PlayerSeekSlider() {
        Padding = new MarginPadding(8);

        InternalChild = bar = new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 4,
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Children = [
                pill(PlayerColours.Track),
                played = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Width = 0,
                    Child = pill(PlayerColours.Progress),
                },
                // The knob travels within the bar inset by half its width, so it never sticks out at 0% / 100%.
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = knob_width / 2 },
                    Child = knob = new Knob
                    {
                        Size = new Vector2(knob_width, knob_height),
                        RelativePositionAxes = Axes.X,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.Centre,
                    },
                },
            ],
        };
    }

    /// <summary>
    /// Shows <paramref name="progress"/> (0..1). Animated: a soft eased jump; otherwise immediate.
    /// Ignored while scrubbing.
    /// </summary>
    public void SetProgress(float progress, bool animate = true) {
        if (IsDragging) return;

        progress = Math.Clamp(progress, 0, 1);

        // Restarting the same transform would only slow the glide down, so only start one for a new position.
        if (progress == displayedTarget) return;

        displayedTarget = progress;

        // Coming back after not being updated (its page was suspended under a popup, the window was minimised, ...):
        // show where it is now instead of sliding there from where it was left.
        bool wasAway = Clock.CurrentTime - lastUpdateTime > away_threshold;
        show(progress, animate && !wasAway ? move_duration : 0);
    }

    /// <summary>How long without updates counts as "away" (a few frames' worth would still animate).</summary>
    private const double away_threshold = 250;

    private double lastUpdateTime = double.MinValue;

    protected override void Update() {
        base.Update();
        lastUpdateTime = Clock.CurrentTime;
    }

    private void show(float progress, double duration) {
        played.ResizeWidthTo(progress, duration, Easing.OutQuint);
        knob.MoveToX(progress, duration, Easing.OutQuint);
    }

    // --- position helpers ---

    /// <summary>Progress (0..1) at a screen position, along the knob's travel.</summary>
    private float progressAt(Vector2 screenSpacePosition) {
        var local = bar.ToLocalSpace(screenSpacePosition);
        float travel = bar.DrawWidth - knob_width;
        return travel <= 0 ? 0 : Math.Clamp((local.X - knob_width / 2) / travel, 0, 1);
    }

    private bool isWithinCancelBounds(Vector2 screenSpacePosition) {
        var local = ToLocalSpace(screenSpacePosition);
        return local.X >= -cancel_margin && local.X <= DrawWidth + cancel_margin
               && local.Y >= -cancel_margin && local.Y <= DrawHeight + cancel_margin;
    }

    // --- scrubbing (shared by mouse and touch) ---

    private void beginDrag(Vector2 screenSpacePosition) {
        IsDragging = true;
        knob.Grabbed = true;
        moveDrag(screenSpacePosition);
    }

    private void moveDrag(Vector2 screenSpacePosition) {
        if (!IsDragging) return;

        // Dragged too far away: let go right there, as a cancelled scrub.
        if (!isWithinCancelBounds(screenSpacePosition)) {
            stopDrag();
            DragCancelled?.Invoke();
            return;
        }

        float progress = progressAt(screenSpacePosition);
        show(progress, 0);
        DragMoved?.Invoke(progress);
    }

    private void endDrag(Vector2 screenSpacePosition) {
        if (!IsDragging) return; // already cancelled

        stopDrag();
        SeekRequested?.Invoke(progressAt(screenSpacePosition));
    }

    private void stopDrag() {
        IsDragging = false;
        knob.Grabbed = false;
        displayedTarget = -1; // whatever is shown next should animate from here
    }

    // --- mouse ---

    protected override bool OnMouseDown(MouseDownEvent e) {
        if (e.Button != MouseButton.Left || !enabled || activeTouch != null) return false;

        mouseScrubbing = true;
        beginDrag(e.ScreenSpaceMousePosition);
        return true;
    }

    // Taking the drag keeps mouse moves coming even outside the slider (needed to notice going out of bounds).
    protected override bool OnDragStart(DragStartEvent e) => mouseScrubbing;

    protected override void OnDrag(DragEvent e) {
        if (mouseScrubbing) moveDrag(e.ScreenSpaceMousePosition);
    }

    protected override void OnMouseUp(MouseUpEvent e) {
        if (e.Button != MouseButton.Left || !mouseScrubbing) return;

        mouseScrubbing = false;
        endDrag(e.ScreenSpaceMousePosition);
    }

    // --- touch ---

    protected override bool OnTouchDown(TouchDownEvent e) {
        if (activeTouch != null || mouseScrubbing || !enabled) return false;

        activeTouch = e.Touch.Source;
        beginDrag(e.ScreenSpaceTouchDownPosition);
        return true;
    }

    protected override void OnTouchMove(TouchMoveEvent e) {
        if (e.Touch.Source == activeTouch) moveDrag(e.ScreenSpaceTouch.Position);
    }

    protected override void OnTouchUp(TouchUpEvent e) {
        if (e.Touch.Source != activeTouch) return;

        activeTouch = null;
        endDrag(e.ScreenSpaceTouch.Position);
    }

    private static CircularContainer pill(Colour4 colour) => new()
    {
        RelativeSizeAxes = Axes.Both,
        Masking = true,
        Child = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Colour = colour,
        },
    };

    /// <summary>Figma "Time Knob": accent pill, brighter while hovered or held.</summary>
    private partial class Knob : CircularContainer
    {
        private const double hover_duration = 150;

        // Bound to the theme's live accent.
        private readonly Bindable<Colour4> accent = new Bindable<Colour4>();

        private readonly Box fill;
        private bool hovered;
        private bool grabbed;

        public bool Grabbed {
            set {
                grabbed = value;
                updateColour(hover_duration);
            }
        }

        public Knob() {
            Masking = true;
            Child = fill = new Box { RelativeSizeAxes = Axes.Both };
        }

        [BackgroundDependencyLoader]
        private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);

        protected override void LoadComplete() {
            base.LoadComplete();
            accent.BindValueChanged(_ => updateColour(PlayerTheme.TRANSITION_DURATION), true);
        }

        protected override bool OnHover(HoverEvent e) {
            hovered = true;
            updateColour(hover_duration);
            return false;
        }

        protected override void OnHoverLost(HoverLostEvent e) {
            hovered = false;
            updateColour(hover_duration);
        }

        private void updateColour(double duration) =>
            fill.FadeColour(hovered || grabbed ? PlayerTheme.Highlighted(accent.Value) : accent.Value, duration, Easing.OutQuint);
    }
}
