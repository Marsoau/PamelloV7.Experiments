using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>A tab that isn't made yet: its name and "placeholder", centred.</summary>
public partial class PlaceholderSection : SectionScreen
{
    public PlaceholderSection(string name) {
        InternalChild = new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(4),
            Children = [
                new SpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = name,
                    Font = new FontUsage("Inter", 26),
                    Colour = PlayerColours.TextPrimary,
                },
                new SpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = "placeholder",
                    Font = new FontUsage("Inter", 12),
                    Colour = PlayerColours.TextSecondary,
                },
            ],
        };
    }
}
