using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Small player control button (Figma "Button"): 20px high, radius 8, Inter SemiBold 12.
/// Active = the button's Enabled bindable.
/// Inactive: raised background, grey text (as drawn in the design). Active: inset background, white text;
/// hovering an active button lightens its background.
/// </summary>
public partial class PlayerButton : TouchButton
{
    private const float transition_duration = 150;

    private readonly Container content;
    private readonly Box background;
    private readonly SpriteText text;

    public string Text {
        get => text.Text.ToString();
        set => text.Text = value;
    }

    public PlayerButton() {
        Height = 20;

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
                    Colour = PlayerColours.Raised,
                },
                text = new SpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Font = new FontUsage("Inter", 12, "SemiBold"),
                    Colour = PlayerColours.TextInactive,
                },
            ],
        });
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        Enabled.BindValueChanged(_ => updateColours(), true);
    }

    protected override bool OnHover(osu.Framework.Input.Events.HoverEvent e) {
        updateColours();
        return base.OnHover(e);
    }

    protected override void OnHoverLost(osu.Framework.Input.Events.HoverLostEvent e) {
        base.OnHoverLost(e);
        updateColours();
    }

    /// <summary>Inactive: raised + grey text. Active: inset + white text, a step lighter while hovered.</summary>
    private void updateColours() {
        bool active = Enabled.Value;

        var backgroundColour = !active ? PlayerColours.Raised
            : IsHovered ? PlayerColours.InsetHover
            : PlayerColours.Inset;

        background.FadeColour(backgroundColour, transition_duration, Easing.OutQuint);
        text.FadeColour(active ? PlayerColours.TextPrimary : PlayerColours.TextInactive, transition_duration, Easing.OutQuint);
    }

    protected override void OnPressed() {
        if (Enabled.Value)
            content.ScaleTo(0.92f, 600, Easing.OutQuint);
    }

    protected override void OnReleased() => content.ScaleTo(1, 600, Easing.OutElastic);
}
