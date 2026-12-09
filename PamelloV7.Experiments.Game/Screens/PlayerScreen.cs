using osu.Framework.Graphics;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The mini player tab: the Figma "Player Component", centred in the page area (which, at the app's layout size,
/// leaves the 10px gap around it). Scaling is done for the whole app, not here.
/// </summary>
public partial class PlayerScreen : SectionScreen
{
    public PlayerScreen() {
        InternalChild = new PlayerComponent
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
        };
    }
}
