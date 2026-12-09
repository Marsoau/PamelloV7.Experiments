using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Logging;
using PamelloV7.Core.Audio;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Wrapper.Extensions;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Time Control Container": current time, seek slider, total time.
/// Shows the server's playback time (the slider eases to each new time). Seeking only sends a rewind command:
/// if the server actually rewinds, the new time shows up the same way as any other time change.
/// While the knob is dragged, the current-time text previews the time under it, in the accent colour.
/// </summary>
public partial class PlayerTimeline : CompositeDrawable
{
    // The design uses Inter Medium, which isn't bundled; Regular matched the Figma render best.
    private static readonly FontUsage time_font = new("Inter", 12, "Regular");

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    // Local copies, bound to the client's: osu!framework unbinds them when this is disposed (binding the client's
    // bindables directly would keep this alive, and getting callbacks, after its screen is gone).
    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly Bindable<RemoteSong> currentSong = new Bindable<RemoteSong>();
    private PamelloWatch watch;

    private SpriteText passedText = null!;
    private SpriteText totalText = null!;
    private PlayerSeekSlider slider = null!;

    // Last known server state.
    private int passed;
    private int total;

    public PlayerTimeline() {
        Padding = new MarginPadding { Horizontal = 4 };
    }

    // Bound to the theme's live accent (the time preview while scrubbing).
    private readonly Bindable<Colour4> accent = new Bindable<Colour4>();

    [BackgroundDependencyLoader]
    private void load(PlayerTheme theme) {
        accent.BindTo(theme.Accent);

        InternalChild = new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            ColumnDimensions = [
                new Dimension(GridSizeMode.AutoSize),
                new Dimension(),
                new Dimension(GridSizeMode.AutoSize),
            ],
            Content = new[]
            {
                new Drawable[]
                {
                    passedText = timeText(),
                    slider = new PlayerSeekSlider { RelativeSizeAxes = Axes.Both },
                    totalText = timeText(),
                },
            },
        };

        slider.SeekRequested += seek;
        slider.DragMoved += progress => {
            passedText.Text = formatTime(timeAt(progress));
            updatePassedColour();
        };
        slider.DragCancelled += showServerTime;
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        accent.BindValueChanged(_ => updatePassedColour(), true);

        // Reflects the server's playback time, re-read whenever the player changes on the server.
        selectedPlayer.BindTo(pamello.SelectedPlayer);
        currentSong.BindTo(pamello.CurrentSong);
        selectedPlayer.BindValueChanged(_ => Schedule(updateState));
        currentSong.BindValueChanged(_ => Schedule(updateState));
        watch = pamello.Watch(() => Schedule(updateState), () => [pamello.SelectedPlayer.Value]);

        updateState();
    }

    private void updateState() {
        var queue = pamello.SelectedPlayer.Value?.Queue;
        bool hasSong = queue != null && pamello.CurrentSong.Value != null && queue.CurrentSongTimeTotal > 0;

        passed = hasSong ? queue.CurrentSongTimePassed : 0;
        total = hasSong ? queue.CurrentSongTimeTotal : 0;

        // Nothing to seek in without a song.
        slider.Enabled = hasSong;

        if (!slider.IsDragging)
            showServerTime();

        totalText.Text = formatTime(total);
    }

    /// <summary>Back to displaying the server's current time (after a drag, or on any update).</summary>
    private void showServerTime() {
        passedText.Text = formatTime(passed);
        updatePassedColour();
        slider.SetProgress(total > 0 ? (float)passed / total : 0);
    }

    /// <summary>Accent while previewing a seek, normal text otherwise.</summary>
    private void updatePassedColour() =>
        passedText.Colour = slider.IsDragging ? accent.Value : PlayerColours.TextPrimary;

    private void seek(float progress) {
        // The slider's preview ends here; keep showing the server's time until it reports the rewind.
        showServerTime();

        if (total <= 0) return;

        int seconds = timeAt(progress);
        send(() => pamello.Client.Commands.PlayerQueueCurrentSongRewind(new AudioTime(seconds)));
    }

    private int timeAt(float progress) => (int)MathF.Round(Math.Clamp(progress, 0, 1) * total);

    private static async void send(Func<System.Threading.Tasks.Task> command) {
        try {
            await command();
        }
        catch (Exception e) {
            Logger.Error(e, "Pamello: PlayerQueueCurrentSongRewind failed");
        }
    }

    /// <summary>Seconds as "1:32" (like the design), or "1:02:03" for an hour or more.</summary>
    private static string formatTime(int seconds) {
        var time = TimeSpan.FromSeconds(Math.Max(seconds, 0));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time:mm\\:ss}" : $"{time.Minutes}:{time:ss}";
    }

    // Every digit takes the same width (the colon stays narrow), so the text doesn't change width each second
    // and push the slider around. There's no monospace font bundled; this is how osu! does it for counters.
    private static SpriteText timeText() => new TimeText
    {
        Anchor = Anchor.Centre,
        Origin = Anchor.Centre,
        Font = time_font.With(fixedWidth: true),
        Colour = PlayerColours.TextPrimary,
    };

    private partial class TimeText : SpriteText
    {
        protected override char[] FixedWidthExcludeCharacters => [':'];
    }

    protected override void Dispose(bool isDisposing) {
        watch?.Dispose();
        base.Dispose(isDisposing);
    }
}
