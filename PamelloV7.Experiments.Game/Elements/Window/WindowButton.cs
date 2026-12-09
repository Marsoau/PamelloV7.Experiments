using System;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Elements.Window;

public enum WindowButtonIcon
{
    Minimise,
    Maximise,
    Restore,
    Close,
    Pin,
}

/// <summary>
/// Title bar button, in the player buttons' style: 20px high, radius 8, inset background that lightens on hover.
/// The close button lights up in the fixed "warning" red instead (not the accent: closing isn't a primary action).
/// A toggle button (<see cref="Active"/>) is white with a dark icon while on, and looks like the others while off.
/// Icons are drawn from one thin, round-ended stroke, so they all have the same weight and a soft look.
/// </summary>
public partial class WindowButton : TouchButton
{
    public const float WIDTH = 36;

    private const double transition_duration = 150;

    /// <summary>Duration of the pin icon's turn when toggled (eased, like the rest of the UI's value changes).</summary>
    private const double toggle_duration = 750;

    /// <summary>Stroke width of every icon line.</summary>
    private const float stroke = 1.25f;

    private readonly bool isClose;

    private readonly Container content;
    private readonly Box background;
    private readonly Container iconContainer;

    private WindowButtonIcon? icon;

    /// <summary>Toggle state. Only toggle buttons change it; it's off for the others.</summary>
    public readonly BindableBool Active = new BindableBool();

    public WindowButtonIcon Icon {
        get => icon ?? WindowButtonIcon.Minimise;
        set {
            if (icon == value) return;

            icon = value;
            iconContainer.Child = createIcon(value);
        }
    }

    public WindowButton(WindowButtonIcon icon) {
        isClose = icon == WindowButtonIcon.Close;
        Size = new Vector2(WIDTH, TitleBar.BUTTON_HEIGHT);

        AddInternal(content = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Masking = true,
            CornerRadius = 8,
            Children = [
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = PlayerColours.Inset,
                },
                iconContainer = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Colour = PlayerColours.TextPrimary,
                },
            ],
        });

        Icon = icon;
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        Active.BindValueChanged(_ => {
            updateColours(transition_duration);
            updateIconRotation(toggle_duration);
        }, true);
        FinishTransforms(true);
    }

    protected override bool OnHover(HoverEvent e) {
        updateColours(transition_duration);
        return base.OnHover(e);
    }

    protected override void OnHoverLost(HoverLostEvent e) {
        base.OnHoverLost(e);
        updateColours(transition_duration);
    }

    protected override void OnPressed() => content.ScaleTo(0.92f, 600, Easing.OutQuint);

    protected override void OnReleased() => content.ScaleTo(1, 600, Easing.OutElastic);

    private void updateColours(double duration) {
        var colour = Active.Value ? (IsHovered ? PlayerColours.Progress : PlayerColours.TextPrimary)
            : !IsHovered ? PlayerColours.Inset
            : isClose ? PlayerColours.Danger
            : PlayerColours.InsetHover;

        background.FadeColour(colour, duration, Easing.OutQuint);
        iconContainer.FadeColour(Active.Value ? PlayerColours.Background : PlayerColours.TextPrimary, duration, Easing.OutQuint);
    }

    /// <summary>The pin stands upright while pinned and leans over while not.</summary>
    private void updateIconRotation(double duration) {
        float rotation = Icon == WindowButtonIcon.Pin && !Active.Value ? 45 : 0;
        iconContainer.RotateTo(rotation, duration, Easing.OutQuint);
    }

    /// <summary>One of the title bar's icons (thin, round-ended strokes, centred), for use elsewhere too.</summary>
    public static Drawable CreateIcon(WindowButtonIcon type) => createIcon(type);

    // Icons, in coordinates around the button's centre.
    private static Drawable createIcon(WindowButtonIcon type) => type switch
    {
        WindowButtonIcon.Minimise => lines(
            (new Vector2(-4.5f, 0), new Vector2(4.5f, 0))),

        WindowButtonIcon.Maximise => lines(
            (new Vector2(-4, -4), new Vector2(4, -4)),
            (new Vector2(4, -4), new Vector2(4, 4)),
            (new Vector2(4, 4), new Vector2(-4, 4)),
            (new Vector2(-4, 4), new Vector2(-4, -4))),

        // Front square bottom-left; of the back square only the parts not behind the front one.
        WindowButtonIcon.Restore => lines(
            (new Vector2(-4.25f, -2.25f), new Vector2(2.25f, -2.25f)),
            (new Vector2(2.25f, -2.25f), new Vector2(2.25f, 4.25f)),
            (new Vector2(2.25f, 4.25f), new Vector2(-4.25f, 4.25f)),
            (new Vector2(-4.25f, 4.25f), new Vector2(-4.25f, -2.25f)),
            (new Vector2(-2.25f, -2.25f), new Vector2(-2.25f, -4.25f)),
            (new Vector2(-2.25f, -4.25f), new Vector2(4.25f, -4.25f)),
            (new Vector2(4.25f, -4.25f), new Vector2(4.25f, 2.25f)),
            (new Vector2(4.25f, 2.25f), new Vector2(2.25f, 2.25f))),

        // Push pin: a trapezoid body (narrow top, wide bottom) and a needle half its height.
        WindowButtonIcon.Pin => lines(
            (new Vector2(-1.75f, -4.5f), new Vector2(1.75f, -4.5f)),
            (new Vector2(1.75f, -4.5f), new Vector2(3.75f, 1.5f)),
            (new Vector2(3.75f, 1.5f), new Vector2(-3.75f, 1.5f)),
            (new Vector2(-3.75f, 1.5f), new Vector2(-1.75f, -4.5f)),
            (new Vector2(0, 1.5f), new Vector2(0, 4.5f))),

        _ => lines(
            (new Vector2(-3.5f, -3.5f), new Vector2(3.5f, 3.5f)),
            (new Vector2(-3.5f, 3.5f), new Vector2(3.5f, -3.5f))),
    };

    private static Container lines(params (Vector2 from, Vector2 to)[] segments) {
        var container = new Container { Anchor = Anchor.Centre, Origin = Anchor.Centre };

        foreach (var (from, to) in segments)
            container.Add(line(from, to));

        return container;
    }

    /// <summary>A stroke from <paramref name="from"/> to <paramref name="to"/> with round ends (which also round the corners where lines meet).</summary>
    private static Drawable line(Vector2 from, Vector2 to) {
        var delta = to - from;

        return new CircularContainer
        {
            Size = new Vector2(delta.Length + stroke, stroke),
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Position = (from + to) / 2,
            Rotation = MathF.Atan2(delta.Y, delta.X) * 180 / MathF.PI,
            Masking = true,
            Child = new Box { RelativeSizeAxes = Axes.Both },
        };
    }
}
