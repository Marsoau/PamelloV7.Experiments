using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Elements.Queue;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Players;

/// <summary>
/// One player in the <see cref="PlayerList"/>, in the queue rows' style: its id in a square where a queue entry has its
/// cover (the same size, on the empty cover's background), then its name. Grey text, white for the selected player.
/// Only displays; taps are handled by the list.
/// </summary>
public partial class PlayerRow : CompositeDrawable
{
    private const float square_size = 22;
    private const float gap = 8;
    private const double transition_duration = 150;

    private static readonly FontUsage font = new("Inter", weight: "Regular");

    public RemotePlayer Player { get; private set; }

    private readonly SpriteText id;
    private readonly SpriteText name;

    private bool isSelected;
    private bool pressed;

    public PlayerRow() {
        RelativeSizeAxes = Axes.X;
        Height = QueueRow.HEIGHT;

        InternalChildren = [
            new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Size = new Vector2(square_size),
                Masking = true,
                CornerRadius = 5,
                Children = [
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PlayerColours.Raised,
                    },
                    id = new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Font = font.With(size: 12),
                    },
                ],
            },
            new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = square_size + gap },
                Child = name = new SpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    RelativeSizeAxes = Axes.X,
                    Truncate = true,
                    Font = font.With(size: 14),
                },
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();
        updateColours(0);
    }

    /// <summary>Shows <paramref name="player"/>. Called on every update of it, so everything is re-read.</summary>
    public void Show(RemotePlayer player, bool selected) {
        Player = player;

        id.Text = player.Id.ToString();
        name.Text = player.Name?.Normalize() ?? "";

        if (selected == isSelected) return;

        isSelected = selected;
        updateColours(transition_duration);
    }

    /// <summary>A finger / the mouse is down on the row (a tap would go to this player).</summary>
    public bool Pressed {
        set {
            if (pressed == value) return;

            pressed = value;
            updateColours(transition_duration);
        }
    }

    protected override bool OnHover(HoverEvent e) {
        updateColours(transition_duration);
        return false;
    }

    protected override void OnHoverLost(HoverLostEvent e) => updateColours(transition_duration);

    private void updateColours(double duration) {
        bool lit = pressed || IsHovered;

        id.FadeColour(isSelected ? PlayerColours.TextPrimary : lit ? PlayerColours.TextHover : PlayerColours.TextInactive, duration, Easing.OutQuint);
        name.FadeColour(isSelected ? PlayerColours.TextPrimary : lit ? PlayerColours.TextHover : PlayerColours.TextSecondary, duration, Easing.OutQuint);
    }
}
