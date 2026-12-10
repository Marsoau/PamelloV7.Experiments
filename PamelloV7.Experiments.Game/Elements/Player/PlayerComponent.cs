using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Player Component": 400 wide, radius 10, Black 3, stacked info panel (120) + controls (32).
/// </summary>
public partial class PlayerComponent : CompositeDrawable
{
    public const float WIDTH = 400;

    public PlayerComponent() {
        Width = WIDTH;
        AutoSizeAxes = Axes.Y;
        Masking = true;
        CornerRadius = 10;

        InternalChildren = [
            new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PlayerColours.Card,
            },
            new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Children = [
                    new PlayerInfo(),
                    new PlayerControls(),
                ],
            },
        ];
    }
}
