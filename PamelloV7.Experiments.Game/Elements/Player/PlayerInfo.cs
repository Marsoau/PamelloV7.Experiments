using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Experiments.Game.Screens;
using PamelloV7.Wrapper;
using PamelloV7.Wrapper.Entities;
using PamelloV7.Wrapper.Extensions;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Player Info Container": 400x120, padding 10, gap 10, Black 2, radius 10.
/// Cover on the left; on the right the song name and "Added by" at the top, song id and the speaker toggle at the bottom.
/// </summary>
public partial class PlayerInfo : CompositeDrawable
{
    // The design uses Inter Medium for these, which isn't bundled. Regular matched the Figma render better than SemiBold.
    private static readonly FontUsage medium = new("Inter", weight: "Regular");

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    // Local copies, bound to the client's: osu!framework unbinds them when this is disposed (binding the client's
    // bindables directly would keep this alive, and getting callbacks, after its screen is gone).
    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly Bindable<RemoteSong> currentSong = new Bindable<RemoteSong>();
    private PamelloWatch watch;

    // Not there in the visual tests, which show the player on its own.
    [Resolved(canBeNull: true)]
    private PageStack pages { get; set; }

    private SongCover cover = null!;
    private SpriteText title = null!;
    private FillFlowContainer addedByRow = null!;
    // "<prefix><first name><separator><second name>", names in the accent colour; tapping a name opens that user's page.
    private SpriteText addedByPrefix = null!;
    private UserNameButton firstAdderName = null!;
    private SpriteText addedBySeparator = null!;
    private UserNameButton secondAdderName = null!;
    private SpriteText songId = null!;
    private WindowButton speaker = null!;
    private WindowButton favorite = null!;

    private readonly Bindable<RemoteUser> user = new Bindable<RemoteUser>();

    [Resolved]
    private SpeakerListener speakerListener { get; set; } = null!;

    private readonly IBindable<bool> listening = new Bindable<bool>();

    // Who added the current entry to the queue, and who added the song to Pamello.
    private readonly UserSlot queueAdder = new();
    private readonly UserSlot songAdder = new();

    public PlayerInfo() {
        RelativeSizeAxes = Axes.X;
        Height = 120;
        Masking = true;
        CornerRadius = 10;
    }

    private PlayerTheme theme = null!;

    [BackgroundDependencyLoader]
    private void load(PlayerTheme theme) {
        this.theme = theme;

        InternalChildren = [
            new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PlayerColours.Inset,
            },
            new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding(10),
                Children = [
                    // Tapping the cover opens the song's info page (placeholder trigger, to try popup pages out).
                    new CoverButton
                    {
                        Action = openSongInfo,
                        Child = cover = new SongCover(),
                    },
                    // Figma "Player Text Container": fills what the cover leaves (+10 gap); top and bottom parts pushed apart.
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 100 + 10 },
                        Children = [
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(3),
                                Children = [
                                    title = new SpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Truncate = true,
                                        Font = medium.With(size: 26),
                                        Colour = PlayerColours.TextPrimary,
                                    },
                                    addedByRow = new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Alpha = 0,
                                        Children = [
                                            addedByPrefix = secondary(),
                                            firstAdderName = new UserNameButton { Action = () => openUserInfo(firstAdderName.User) },
                                            addedBySeparator = secondary(),
                                            secondAdderName = new UserNameButton { Action = () => openUserInfo(secondAdderName.User) },
                                        ],
                                    },
                                ],
                            },
                            // Figma "Status Text Container": Inter Bold 12, white 20%, id on the left.
                            songId = new SpriteText
                            {
                                Anchor = Anchor.BottomLeft,
                                Origin = Anchor.BottomLeft,
                                Font = new FontUsage("Inter", 12, "Bold"),
                                Colour = PlayerColours.TextFaint,
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.BottomRight,
                                Origin = Anchor.BottomRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(6),
                                Children = [
                                    // Whether the current song is one of your favorites; tapping adds / removes it.
                                    favorite = new WindowButton(LineIcon.Heart)
                                    {
                                        Width = TitleBar.BUTTON_HEIGHT,
                                        AccentWhenActive = true,
                                        Action = toggleFavorite,
                                    },
                                    // Listening to the player in the app: lit only while its audio is actually playing here.
                                    speaker = new WindowButton(LineIcon.Speaker)
                                    {
                                        Width = TitleBar.BUTTON_HEIGHT,
                                        PositiveWhenActive = true,
                                        Action = () => speakerListener.Toggle(),
                                    },
                                ],
                            },
                        ],
                    },
                ],
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        listening.BindTo(speakerListener.Listening);
        listening.BindValueChanged(on => speaker.Active.Value = on.NewValue, true);

        // The whole player's accent follows the current song's cover (default red when there's no colour to take).
        cover.Accent.BindValueChanged(c => theme.Accent.Value = c.NewValue ?? PlayerColours.DefaultAccent, true);

        // Everything here reflects the server's state and is re-read whenever it changes, whoever changed it.
        selectedPlayer.BindTo(pamello.SelectedPlayer);
        currentSong.BindTo(pamello.CurrentSong);
        user.BindTo(pamello.User);
        selectedPlayer.BindValueChanged(_ => Schedule(updateState));
        currentSong.BindValueChanged(_ => Schedule(updateState));
        user.BindValueChanged(_ => Schedule(updateState));
        watch = pamello.Watch(() => Schedule(updateState), () => [
            pamello.SelectedPlayer.Value,
            pamello.CurrentSong.Value,
            pamello.User.Value,
            queueAdder.User,
            songAdder.User,
        ]);

        updateState();
    }

    private void updateState() {
        var player = pamello.SelectedPlayer.Value;
        var song = pamello.CurrentSong.Value;
        var queue = player?.Queue;

        cover.SetCover(song?.CoverUrl);
        // Composed form: some titles spell letters like "й" as a base letter + combining mark, which the font draws apart.
        title.Text = song?.Name?.Normalize() ?? "";
        songId.Text = song?.Id.ToString() ?? "";

        // The queue entry being played; only trusted if it really is the current song.
        var entry = queue?.Entries?.ElementAtOrDefault(queue.Position);
        if (entry != null && entry.Song.Id != song?.Id) entry = null;

        // Note: the wrapper types the entry's Adder as a song, but its id is the user's id, so users are loaded by id.
        int queueAdderId = entry?.Adder.Id ?? 0;
        int songAdderId = song?.AddedBy.Id ?? 0;
        queueAdder.Track(queueAdderId, pamello.Client, a => Schedule(a), updateState);
        songAdder.Track(songAdderId, pamello.Client, a => Schedule(a), updateState);

        updateAddedBy(queueAdderId, songAdderId);
        addedByRow.Alpha = song != null ? 1 : 0;

        speaker.Enabled.Value = player != null;

        var me = pamello.User.Value;
        favorite.Enabled.Value = song != null && me != null;
        favorite.Active.Value = song != null && me?.FavoriteSongs?.InternalIds.Contains(song.Id) == true;
    }

    /// <summary>Asks the server to add / remove the current song; the heart changes when the server reports it.</summary>
    private async void toggleFavorite() {
        if (currentSong.Value is not { } song) return;

        string songs = song.Id.ToString();

        try {
            if (favorite.Active.Value)
                await pamello.Client.Commands.SongFavoritesRemove(songs);
            else
                await pamello.Client.Commands.SongFavoritesAdd(songs);
        }
        catch (System.Exception e) {
            osu.Framework.Logging.Logger.Error(e, "Pamello: changing the song's favorite failed");
        }
    }

    /// <summary>
    /// "Added automatically &amp; by B"   - nobody queued it (e.g. Feed Random), B added the song to Pamello
    /// "Added by A &amp; B"               - A queued it, B added the song to Pamello
    /// "Added by A"                   - the same person did both (or who added the song is unknown)
    /// </summary>
    private void updateAddedBy(int queueAdderId, int songAdderId) {
        string queueName = name(queueAdder);
        string songName = name(songAdder);

        if (queueAdderId == 0) {
            if (songAdderId == 0)
                set("Added automatically", null, "", null);
            else
                set("Added automatically & by ", songAdder, "", null);
        }
        else if (songAdderId == 0 || songAdderId == queueAdderId) {
            set("Added by ", queueAdder, "", null);
        }
        else {
            set("Added by ", queueAdder, " & ", songAdder);
        }

        void set(string prefix, UserSlot first, string separator, UserSlot second) {
            addedByPrefix.Text = prefix;
            addedBySeparator.Text = separator;
            firstAdderName.Show(first?.User, first == null ? "" : name(first));
            secondAdderName.Show(second?.User, second == null ? "" : name(second));
        }
    }

    // Placeholder while the user is still loading.
    private static string name(UserSlot slot) => slot.User?.Name ?? "…";

    private static SpriteText secondary() => new()
    {
        Font = new FontUsage("Inter", 12, "Regular"),
        Colour = PlayerColours.TextSecondary,
    };

    /// <summary>
    /// A user's name in the accent colour (lighter while hovered); tapping it opens their page.
    /// Not tappable while there's no user (nobody, or still loading).
    /// </summary>
    private partial class UserNameButton : TouchButton
    {
        /// <summary>The user named, or null.</summary>
        public RemoteUser User { get; private set; }

        private readonly SpriteText text;
        private readonly Bindable<Colour4> accent = new Bindable<Colour4>();

        public UserNameButton() {
            AutoSizeAxes = Axes.Both;
            AddInternal(text = new SpriteText { Font = medium.With(size: 12) });
        }

        public void Show(RemoteUser user, string name) {
            User = user;
            text.Text = name;
            Enabled.Value = user != null;
        }

        [BackgroundDependencyLoader]
        private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);

        protected override void LoadComplete() {
            base.LoadComplete();
            accent.BindValueChanged(_ => updateColour(), true);
            FinishTransforms(true);
        }

        protected override bool OnHover(osu.Framework.Input.Events.HoverEvent e) {
            updateColour();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(osu.Framework.Input.Events.HoverLostEvent e) {
            base.OnHoverLost(e);
            updateColour();
        }

        private void updateColour() =>
            text.FadeColour(IsHovered && Enabled.Value ? PlayerTheme.Highlighted(accent.Value) : accent.Value, PlayerTheme.TRANSITION_DURATION, Easing.OutQuint);
    }

    /// <summary>
    /// A user referenced by id (0 = none), loaded from the server when the id changes.
    /// </summary>
    private sealed class UserSlot
    {
        public RemoteUser User { get; private set; }

        private int trackedId;

        public void Track(int id, PamelloClient client, System.Action<System.Action> schedule, System.Action onLoaded) {
            if (id == trackedId) return;

            trackedId = id;
            User = null;

            if (id == 0) return;

            client.Users.GetSingleAsync(id).ContinueWith(t => schedule(() => {
                // Ignore if a different user was asked for in the meantime.
                if (trackedId != id || !t.IsCompletedSuccessfully || t.Result == null) return;

                User = t.Result;
                onLoaded();
            }));
        }
    }

    protected override void Dispose(bool isDisposing) {
        watch?.Dispose();
        base.Dispose(isDisposing);
    }

    private void openSongInfo() {
        // Only from the main page, and only for a song that's there.
        if (pages?.CurrentPage is MainPage && currentSong.Value is { } song)
            pages.Open(new SongInfoPage(song));
    }

    private void openUserInfo(RemoteUser user) {
        // Only from the main page, and only for a user that's loaded.
        if (pages?.CurrentPage is MainPage && user != null)
            pages.Open(new UserInfoPage(user));
    }

    private partial class CoverButton : TouchButton
    {
        public Drawable Child {
            set => AddInternal(value);
        }

        public CoverButton() {
            AutoSizeAxes = Axes.Both;
        }
    }
}