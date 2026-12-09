using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;
using osu.Framework.Screens;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The app's screen: the Figma "Player Component" on the dark background.
/// Laid out at the minimum window size (player + 10px gap on each side) and scaled uniformly to fit the window,
/// so it grows with the window; any leftover room on one axis is just background.
/// </summary>
public partial class PlayerScreen : Screen
{
    private const float gap = 10;

    public PlayerScreen() {
        InternalChildren = [
            new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PlayerColours.Background,
            },
            new DrawSizePreservingFillContainer
            {
                TargetDrawSize = new Vector2(400 + gap * 2, 152 + gap * 2),
                Strategy = DrawSizePreservationStrategy.Minimum,
                Child = new PlayerComponent
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                },
            },
        ];
    }
}
