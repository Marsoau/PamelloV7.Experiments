using System;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Players;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Wrapper.Extensions;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The main page with no tab selected: the server's players to pick from, laid out like the queue tab
/// (actions on top, the list under them). "Create" makes a new player (which the server also selects).
/// </summary>
public partial class PlayersScreen : SectionScreen
{
    /// <summary>The name every player made here gets (the server tells same-named players apart itself).</summary>
    private const string new_player_name = "MiniClientPlayer";

    private const float gap = 10;

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    private readonly PlayerList list;

    public PlayersScreen() {
        list = new PlayerList { RelativeSizeAxes = Axes.Both };

        InternalChild = new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            Padding = new MarginPadding { Horizontal = gap },
            RowDimensions = [
                new Dimension(GridSizeMode.AutoSize),
                new Dimension(),
            ],
            Content = new[]
            {
                new Drawable[]
                {
                    // 10 from the menu above, and 10 to the first player's square below (the list's own inset counts).
                    new WindowButton("Create")
                    {
                        RelativeSizeAxes = Axes.X,
                        Width = 1,
                        Margin = new MarginPadding { Top = gap, Bottom = gap - PlayerList.TOP_INSET },
                        Action = create,
                    },
                },
                new Drawable[] { list },
            },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        State.BindValueChanged(s => list.Shown = s.NewValue == Visibility.Visible, true);
    }

    private async void create() {
        try {
            await pamello.Client.Commands.PlayerCreate(new_player_name);
        }
        catch (Exception e) {
            Logger.Error(e, "Pamello: PlayerCreate failed");
        }

        // There's no event for a new player: read the list again.
        Schedule(list.Refresh);
    }
}
