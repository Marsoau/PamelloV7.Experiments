using System;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Wrapper.Entities;
using PamelloV7.Wrapper.Entities.Dto.Other;
using PamelloV7.Wrapper.Extensions;

namespace PamelloV7.Experiments.Game.Elements.Queue;

/// <summary>
/// The selected player's queue modes as toggle buttons (the title bar pin's style): Random, Reversed, No Leftovers,
/// Feed Random. Each shows the server's state; pressing one only asks the server to toggle it.
/// </summary>
public partial class QueueModes : CompositeDrawable
{
    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private PamelloWatch watch;

    private readonly Mode[] modes;

    private const float spacing = 6;

    public QueueModes() {
        RelativeSizeAxes = Axes.X;
        AutoSizeAxes = Axes.Y;

        modes = [
            new Mode(LineIcon.Shuffle, q => q.IsRandom, c => c.PlayerQueueIsRandomToggle()),
            new Mode(LineIcon.Reverse, q => q.IsReversed, c => c.PlayerQueueIsReversedToggle()),
            new Mode(LineIcon.NoLeftovers, q => q.IsNoLeftovers, c => c.PlayerQueueIsNoLeftoversToggle()),
            new Mode(LineIcon.FeedRandom, q => q.IsFeedRandom, c => c.PlayerQueueIsFeedRandomToggle()),
        ];

        // The full width, shared equally, with the title bar buttons' gap between them.
        var columns = new Dimension[modes.Length * 2 - 1];
        var cells = new Drawable[columns.Length];

        for (int i = 0; i < modes.Length; i++) {
            var mode = modes[i];
            mode.Button.Action = () => toggle(mode);
            mode.Button.RelativeSizeAxes = Axes.X;
            mode.Button.Width = 1;

            columns[i * 2] = new Dimension();
            cells[i * 2] = mode.Button;

            if (i < modes.Length - 1) {
                columns[i * 2 + 1] = new Dimension(GridSizeMode.Absolute, spacing);
                cells[i * 2 + 1] = Empty();
            }
        }

        InternalChild = new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            ColumnDimensions = columns,
            RowDimensions = [new Dimension(GridSizeMode.AutoSize)],
            Content = new[] { cells },
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        selectedPlayer.BindTo(pamello.SelectedPlayer);
        selectedPlayer.BindValueChanged(_ => Schedule(updateState));
        watch = pamello.Watch(() => Schedule(updateState), () => [pamello.SelectedPlayer.Value]);

        updateState();
    }

    private void updateState() {
        var queue = selectedPlayer.Value?.Queue;

        foreach (var mode in modes) {
            mode.Button.Active.Value = queue != null && mode.IsOn(queue);
            mode.Button.Enabled.Value = queue != null;
        }
    }

    private async void toggle(Mode mode) {
        if (selectedPlayer.Value == null) return;

        try {
            await mode.Toggle(pamello.Client.Commands);
        }
        catch (Exception e) {
            Logger.Error(e, $"Pamello: toggling queue mode {mode.Button.Icon} failed");
        }
    }

    protected override void Dispose(bool isDisposing) {
        watch?.Dispose();
        base.Dispose(isDisposing);
    }

    private sealed class Mode
    {
        public readonly WindowButton Button;
        public readonly Func<RemoteQueueDto, bool> IsOn;
        public readonly Func<PamelloV7.Wrapper.Commands.PamelloCommandsService, Task> Toggle;

        public Mode(LineIcon icon, Func<RemoteQueueDto, bool> isOn, Func<PamelloV7.Wrapper.Commands.PamelloCommandsService, Task> toggle) {
            Button = new WindowButton(icon);
            IsOn = isOn;
            Toggle = toggle;
        }
    }
}
