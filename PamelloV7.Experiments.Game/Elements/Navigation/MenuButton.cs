using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Elements.Navigation;

/// <summary>
/// Menu strip button (a tab, or the close button), the size of the player's buttons (20px high, radius 8,
/// Inter SemiBold 12), but lighter: no background and grey text; hovering only lights the text up (halfway to white).
/// Active (the tab shown) it gets the idle Skip button's background and white text.
/// </summary>
public partial class MenuButton : TouchButton
{
    public const float WIDTH = 62;

    private const double transition_duration = 150;

    /// <summary>Text of a hovered (not selected) button: halfway between the idle grey and white, so it doesn't glare.</summary>
    private static readonly Colour4 hover_text = Colour4.FromHex("CDCDCD");

    /// <summary>Whether this is the tab shown. Stays off for the close button.</summary>
    public readonly BindableBool Active = new BindableBool();

    private readonly Box background;
    private readonly Drawable label;

    /// <summary>A tab with a text label.</summary>
    public MenuButton(string text)
        : this(new SpriteText
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Font = new FontUsage("Inter", 12, "SemiBold"),
            Text = text,
        }, WIDTH) {
    }

    /// <summary>A button with any label (e.g. an icon), coloured like the text.</summary>
    public MenuButton(Drawable label, float width) {
        Size = new osuTK.Vector2(width, 20);

        this.label = label;
        label.Colour = PlayerColours.TextSecondary;

        AddInternal(new Container
        {
            RelativeSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 8,
            Children = [
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = PlayerColours.Inset,
                    Alpha = 0,
                },
                label,
            ],
        });
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        Active.BindValueChanged(_ => updateState(), true);
        FinishTransforms(true);
    }

    protected override bool OnHover(HoverEvent e) {
        updateState();
        return base.OnHover(e);
    }

    protected override void OnHoverLost(HoverLostEvent e) {
        base.OnHoverLost(e);
        updateState();
    }

    private void updateState() {
        background.FadeTo(Active.Value ? 1 : 0, transition_duration, Easing.OutQuint);
        label.FadeColour(Active.Value ? PlayerColours.TextPrimary : IsHovered ? hover_text : PlayerColours.TextSecondary, transition_duration, Easing.OutQuint);
    }
}
