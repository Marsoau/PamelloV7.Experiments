using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Queue;

/// <summary>
/// One queue entry: position, small cover, song name. Grey text, white for the entry being played.
/// Only displays; taps, holds and drags are handled by the <see cref="QueueList"/> it's in.
/// </summary>
public partial class QueueRow : CompositeDrawable
{
    public const float HEIGHT = 28;

    private const float cover_size = 22;

    /// <summary>Space between the row's top edge and its cover's.</summary>
    public const float COVER_INSET = (HEIGHT - cover_size) / 2;
    private const float gap = 8;
    private const double transition_duration = 150;

    private static readonly FontUsage font = new("Inter", weight: "Regular");

    /// <summary>Position in the queue (the server's numbering, from 0; shown from 1).</summary>
    public int Index { get; private set; }

    /// <summary>The entry's song, null while it's still loading.</summary>
    public RemoteSong Song { get; private set; }

    private readonly SpriteText number;
    private readonly SpriteText name;
    private readonly SongCover cover;
    private readonly Checkbox checkbox;
    private readonly Container coverArea;
    private readonly Container nameArea;

    /// <summary>Width the position number takes (for lining up the numbers of all rows).</summary>
    public float NumberWidth => number.DrawWidth;

    /// <summary>
    /// Width of the number column: as wide as the list's widest number (set by the list), numbers right-aligned in it,
    /// so the row starts right at the list's edge and the cover is as far from the number as from the name.
    /// </summary>
    public float NumberColumn {
        set {
            number.X = value;
            coverArea.X = value + gap / 2;
            nameArea.Padding = new MarginPadding { Left = value + cover_size + gap * 2 };
        }
    }

    private bool isCurrent;
    private bool pressed;
    private bool grabbed;

    public QueueRow() {
        RelativeSizeAxes = Axes.X;
        Height = HEIGHT;

        InternalChildren = [
            // Right-aligned, as far from the cover as the name is on its other side.
            number = new SpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreRight,
                Font = font.With(size: 13),
            },
            // The cover's touch target: the full row height, halfway into the gaps on both sides.
            coverArea = new Container
            {
                RelativeSizeAxes = Axes.Y,
                Width = cover_size + gap,
                Children = [
                    cover = new SongCover(cover_size, 5)
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                    },
                    // Takes the cover's place while entries are being selected.
                    // The cover's size, so one turns into the other in place.
                    checkbox = new Checkbox(cover_size)
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Alpha = 0,
                    },
                ],
            },
            nameArea = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Child = name = new SpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    RelativeSizeAxes = Axes.X,
                    Truncate = true,
                    Font = font.With(size: 14),
                },
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();
        updateColours(0);
    }

    /// <summary>Shows entry <paramref name="index"/>. Called on every queue or song update, so everything is re-read.</summary>
    public void Show(int index, RemoteSong song, bool current) {
        Index = index;
        Song = song;

        number.Text = (index + 1).ToString();
        // Composed form: some titles spell letters like "й" as a base letter + combining mark, which the font draws apart.
        name.Text = song?.Name?.Normalize() ?? "";
        cover.SetCover(song?.CoverUrl);

        if (current == isCurrent) return;

        isCurrent = current;
        updateColours(transition_duration);
    }

    /// <summary>Whether a screen-space point is on the cover (taps there open the song, holds will select).</summary>
    public bool IsOverCover(Vector2 screenSpacePosition) => coverArea.ReceivePositionalInputAt(screenSpacePosition);

    /// <summary>Entries are being selected: the cover gives way to a checkbox.</summary>
    public bool SelectMode {
        set {
            if (selectMode == value) return;

            selectMode = value;
            cover.FadeTo(value ? 0 : 1, transition_duration, Easing.OutQuint);
            checkbox.FadeTo(value ? 1 : 0, transition_duration, Easing.OutQuint);
        }
    }

    private bool selectMode;

    /// <summary>Whether this entry is selected (its checkbox is checked).</summary>
    public bool Selected {
        get => checkbox.Checked.Value;
        set => checkbox.Checked.Value = value;
    }

    /// <summary>A finger / the mouse is down on the row's text (a tap would go to this entry).</summary>
    public bool Pressed {
        set {
            if (pressed == value) return;

            pressed = value;
            updateColours(transition_duration);
        }
    }

    /// <summary>The row is being dragged to another place: it's dimmed where it is until dropped.</summary>
    public bool Grabbed {
        set {
            if (grabbed == value) return;

            grabbed = value;
            this.FadeTo(grabbed ? 0.35f : 1, transition_duration, Easing.OutQuint);
        }
    }

    protected override bool OnHover(HoverEvent e) {
        updateColours(transition_duration);
        return false;
    }

    protected override void OnHoverLost(HoverLostEvent e) => updateColours(transition_duration);

    private void updateColours(double duration) {
        bool lit = pressed || IsHovered;

        number.FadeColour(isCurrent ? PlayerColours.TextPrimary : lit ? PlayerColours.TextHover : PlayerColours.TextInactive, duration, Easing.OutQuint);
        name.FadeColour(isCurrent ? PlayerColours.TextPrimary : lit ? PlayerColours.TextHover : PlayerColours.TextSecondary, duration, Easing.OutQuint);
    }
}
