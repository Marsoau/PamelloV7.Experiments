using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using PamelloV7.Experiments.Game.Elements.Queue;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The queue tab: the queue mode toggles, then the selected player's queue right on the window background.
/// Same 10px side margins as the player; the list runs to the bottom edge, scrolling under it.
/// </summary>
public partial class QueueScreen : SectionScreen
{
    private const float gap = 10;

    private readonly QueueList list;

    public QueueScreen() {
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
                    new QueueModes { Margin = new MarginPadding { Top = gap, Bottom = gap - QueueList.TOP_INSET } },
                },
                new Drawable[]
                {
                    // Reaches into the right margin: the scrollbar goes there, the rows end where everything else does.
                    list = new QueueList
                    {
                        RelativeSizeAxes = Axes.Both,
                        Margin = new MarginPadding { Right = -QueueList.SCROLLBAR_GUTTER },
                    },
                },
            },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Text dropped onto the window only goes into the queue while it's the tab shown.
        State.BindValueChanged(s => list.AcceptsDrops = s.NewValue == Visibility.Visible, true);
    }
}
