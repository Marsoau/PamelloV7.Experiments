using System;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Logging;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Wrapper.Extensions;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Player Controls Container": 32px high row, padding 6, gap 6.
/// Holds the Skip and Pause/Resume buttons, then the time slider.
/// </summary>
public partial class PlayerControls : CompositeDrawable
{
    private const float buttons_width = 108;
    private const float gap = 6;

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    // Local copies, bound to the client's: osu!framework unbinds them when this is disposed (binding the client's
    // bindables directly would keep this alive, and getting callbacks, after its screen is gone).
    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly Bindable<RemoteSong> currentSong = new Bindable<RemoteSong>();
    private PamelloWatch watch;

    private PlayerButton skipButton = null!;
    private PlayerButton pauseButton = null!;
    private readonly PlayPauseIcon playPauseIcon = new PlayPauseIcon();

    public PlayerControls() {
        RelativeSizeAxes = Axes.X;
        Height = 32;
        Padding = new MarginPadding(6);
    }

    [BackgroundDependencyLoader]
    private void load() {
        InternalChildren = [
            new FillFlowContainer
            {
                // Figma "Buttons Container": 108 wide, Skip fills what the fixed 40px P/R button leaves.
                Width = buttons_width,
                RelativeSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(gap),
                Children = [
                    skipButton = new PlayerButton
                    {
                        Width = buttons_width - gap - 40,
                        Text = "Skip",
                        Action = skip,
                    },
                    pauseButton = new PlayerButton
                    {
                        Width = 40,
                        Icon = playPauseIcon,
                        Action = pauseOrResume,
                    },
                ],
            },
            // Figma "Time Control Container": fills the rest of the row after the buttons and the gap.
            new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = buttons_width + gap },
                Child = new PlayerTimeline { RelativeSizeAxes = Axes.Both },
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Buttons always reflect the server's state, re-read whenever it changes (whoever changed it).
        // Commands below only ask the server; their results are never used to update the buttons.
        selectedPlayer.BindTo(pamello.SelectedPlayer);
        currentSong.BindTo(pamello.CurrentSong);
        selectedPlayer.BindValueChanged(_ => Schedule(updateState));
        currentSong.BindValueChanged(_ => Schedule(updateState));
        watch = pamello.Watch(() => Schedule(updateState), () => [pamello.SelectedPlayer.Value]);

        updateState();
    }

    private void updateState() {
        var player = pamello.SelectedPlayer.Value;

        // Skip: only when there's something playing. Pause/Resume: whenever there's a player.
        skipButton.Enabled.Value = pamello.CurrentSong.Value != null;
        pauseButton.Enabled.Value = player != null;

        // Shows what pressing it will do: pause while playing, play (resume) while paused.
        playPauseIcon.ShowPlay.Value = player?.IsPaused == true;
    }

    private void skip() => send("PlayerQueueSkip", () => pamello.Client.Commands.PlayerQueueSkip());

    private void pauseOrResume() {
        if (pamello.SelectedPlayer.Value is not { } player) return;

        if (player.IsPaused)
            send("PlayerResume", () => pamello.Client.Commands.PlayerResume());
        else
            send("PlayerPause", () => pamello.Client.Commands.PlayerPause());
    }

    private static async void send(string name, Func<Task> command) {
        try {
            await command();
        }
        catch (Exception e) {
            Logger.Error(e, $"Pamello: {name} failed");
        }
    }

    protected override void Dispose(bool isDisposing) {
        watch?.Dispose();
        base.Dispose(isDisposing);
    }
}
