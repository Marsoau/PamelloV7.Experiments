using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using PamelloV7.Experiments.Game.Elements.Window;

namespace PamelloV7.Experiments.Game.Elements.Queue;

/// <summary>
/// What can be done with the selected queue entries, shown in place of the <see cref="QueueModes"/> while selecting:
/// select / deselect all, and delete. Same button style and layout as the modes (equal widths across, 6 apart).
/// </summary>
public partial class QueueSelectionActions : CompositeDrawable
{
    private const float spacing = 6;

    private readonly QueueList list;
    private readonly WindowButton selectAll;

    public QueueSelectionActions(QueueList list) {
        this.list = list;

        RelativeSizeAxes = Axes.X;
        AutoSizeAxes = Axes.Y;

        var delete = new WindowButton("Delete", danger: true) { Action = list.DeleteSelected };
        selectAll = new WindowButton("Select all") { Action = list.ToggleSelectAll };

        foreach (var button in new[] { selectAll, delete }) {
            button.RelativeSizeAxes = Axes.X;
            button.Width = 1;
        }

        InternalChild = new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            ColumnDimensions = [
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, spacing),
                new Dimension(),
            ],
            RowDimensions = [new Dimension(GridSizeMode.AutoSize)],
            Content = new[] { new[] { selectAll, Empty(), (Drawable)delete } },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        list.AllSelected.BindValueChanged(all => selectAll.Text = all.NewValue ? "Deselect all" : "Select all", true);
    }
}
