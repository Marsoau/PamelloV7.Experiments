using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using PamelloV7.Experiments.Game.Elements.Queue;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The queue tab: the queue mode toggles (or, while entries are selected, what to do with them),
/// then the selected player's queue right on the window background.
/// Same 10px side margins as the player; the list runs to the bottom edge, scrolling under it.
/// </summary>
public partial class QueueScreen : SectionScreen
{
    private const float gap = 10;
    private const double swap_duration = 150;

    private readonly QueueList list;
    private readonly QueueModes modes;
    private readonly QueueSelectionActions actions;

    public QueueScreen() {
        list = new QueueList { RelativeSizeAxes = Axes.Both };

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
                    // 10 from the menu above, and 10 to the first entry's cover below (the list's own inset counts).
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Margin = new MarginPadding { Top = gap, Bottom = gap - QueueList.TOP_INSET },
                        Children = [
                            modes = new QueueModes(),
                            actions = new QueueSelectionActions(list) { Alpha = 0 },
                        ],
                    },
                },
                new Drawable[] { list },
            },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Text dropped onto the window only goes into the queue while it's the tab shown.
        State.BindValueChanged(s => list.AcceptsDrops = s.NewValue == Visibility.Visible, true);

        // While selecting, the selection's actions take the modes' place (a hidden row takes no input).
        list.Selecting.BindValueChanged(s => {
            modes.FadeTo(s.NewValue ? 0 : 1, swap_duration, Easing.OutQuint);
            actions.FadeTo(s.NewValue ? 1 : 0, swap_duration, Easing.OutQuint);
        });
    }
}
