using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Elements.Window;

/// <summary>
/// Title bar button, in the player buttons' style: 20px high, radius 8, inset background that lightens on hover.
/// The close button lights up in the fixed "warning" red instead (not the accent: closing isn't a primary action).
/// A toggle button (<see cref="Active"/>) is white (or green, <see cref="PositiveWhenActive"/>) with a dark icon while on,
/// and looks like the others while off.
/// Icons are the app's <see cref="LineIcons"/>: thin, round-ended strokes, all the same weight and soft.
/// </summary>
public partial class WindowButton : TouchButton
{
    public const float WIDTH = 36;

    private const double transition_duration = 150;

    /// <summary>Duration of the pin icon's turn when toggled (eased, like the rest of the UI's value changes).</summary>
    private const double toggle_duration = 750;

    /// <summary>Lights up in the "warning" red when hovered (close, delete, ...).</summary>
    private readonly bool isDanger;

    private readonly SpriteText textLabel;

    private readonly Container content;
    private readonly Box background;
    private readonly Container iconContainer;

    private LineIcon? icon;

    /// <summary>Toggle state. Only toggle buttons change it; it's off for the others.</summary>
    public readonly BindableBool Active = new BindableBool();

    /// <summary>Lights up in <see cref="PlayerColours.Positive"/> green while on, instead of white.</summary>
    public bool PositiveWhenActive { get; init; }

    /// <summary>Lights up in the player's accent colour while on (following it as it changes), instead of white.</summary>
    public bool AccentWhenActive { get; init; }

    // Not there in the visual tests of the window parts.
    [Resolved(canBeNull: true)]
    private PlayerTheme theme { get; set; }

    private readonly Bindable<Colour4> accent = new Bindable<Colour4>(PlayerColours.DefaultAccent);

    public LineIcon Icon {
        get => icon ?? LineIcon.Minimise;
        set {
            if (icon == value) return;

            icon = value;
            iconContainer.Child = LineIcons.Create(value);
        }
    }

    /// <summary>A text button in the same style (Inter SemiBold 12, like the player's buttons).</summary>
    public WindowButton(string text, bool danger = false)
        : this((LineIcon?)null, danger) {
        iconContainer.Child = textLabel = new SpriteText
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Font = new FontUsage("Inter", 12, "SemiBold"),
            Text = text,
        };
    }

    public WindowButton(LineIcon icon)
        : this((LineIcon?)icon, icon == LineIcon.Close) {
    }

    /// <summary>The text of a text button.</summary>
    public string Text {
        set {
            if (textLabel != null) textLabel.Text = value;
        }
    }

    private WindowButton(LineIcon? icon, bool danger) {
        isDanger = danger;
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

        if (icon is { } i) Icon = i;
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        Active.BindValueChanged(_ => {
            updateColours(transition_duration);
            updateIconRotation(toggle_duration);
        }, true);
        Enabled.BindValueChanged(_ => updateColours(transition_duration));

        if (AccentWhenActive && theme != null) {
            accent.BindTo(theme.Accent);
            accent.BindValueChanged(_ => updateColours(PlayerTheme.TRANSITION_DURATION));
        }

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

    protected override void OnPressed() {
        if (Enabled.Value)
            content.ScaleTo(0.92f, 600, Easing.OutQuint);
    }

    protected override void OnReleased() => content.ScaleTo(1, 600, Easing.OutElastic);

    /// <summary>
    /// Disabled: the player buttons' inactive look (raised background, grey icon), with no hover or toggle state.
    /// </summary>
    private void updateColours(double duration) {
        bool enabled = Enabled.Value;
        bool hovered = enabled && IsHovered;
        bool active = enabled && Active.Value;

        var colour = !enabled ? PlayerColours.Raised
            : active && PositiveWhenActive ? (hovered ? PlayerColours.PositiveHover : PlayerColours.Positive)
            : active && AccentWhenActive ? (hovered ? PlayerTheme.Highlighted(accent.Value) : accent.Value)
            : active ? (hovered ? PlayerColours.Progress : PlayerColours.TextPrimary)
            : !hovered ? PlayerColours.Inset
            : isDanger ? PlayerColours.Danger
            : PlayerColours.InsetHover;

        var iconColour = !enabled ? PlayerColours.TextInactive
            : active ? PlayerColours.Background
            : PlayerColours.TextPrimary;

        background.FadeColour(colour, duration, Easing.OutQuint);
        iconContainer.FadeColour(iconColour, duration, Easing.OutQuint);
    }

    /// <summary>The pin stands upright while pinned and leans over while not.</summary>
    private void updateIconRotation(double duration) {
        float rotation = Icon == LineIcon.Pin && !Active.Value ? 45 : 0;
        iconContainer.RotateTo(rotation, duration, Easing.OutQuint);
    }
}
