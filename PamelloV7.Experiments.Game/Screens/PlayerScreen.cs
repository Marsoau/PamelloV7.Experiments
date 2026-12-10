using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The mini player tab: the Figma "Player Component", centred in the page area (which, at the app's layout size,
/// leaves the 10px gap around it). Scaling is done for the whole app, not here.
/// Text (or a YouTube video) dragged onto the player replaces the entry being played; the card shows an accent outline
/// while something is over it.
/// </summary>
public partial class PlayerScreen : SectionScreen
{
    private const double highlight_duration = 150;

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    // Not there in the visual tests.
    [Resolved(canBeNull: true)]
    private ExternalTextDrop textDrop { get; set; }

    private readonly Bindable<Colour4> accent = new Bindable<Colour4>();

    private readonly Container card;
    private readonly Container dropHighlight;
    private readonly Box dropTint;

    /// <summary>Between the card and the actions strip under it.</summary>
    private const float gap = 10;

    public PlayerScreen() {
        card = new Container
        {
            AutoSizeAxes = Axes.Both,
            Children = [
                new PlayerComponent(),
                // Over the card, same shape: an accent outline and a faint accent tint.
                dropHighlight = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 10,
                    BorderThickness = 2,
                    Alpha = 0,
                    Child = dropTint = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.08f,
                    },
                },
            ],
        };

        // The card with the actions strip under it, centred together.
        InternalChild = new FillFlowContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(gap),
            Children = [card, new PlayerActions()],
        };
    }

    [BackgroundDependencyLoader]
    private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);

    protected override void LoadComplete() {
        base.LoadComplete();

        accent.BindValueChanged(c => {
            dropHighlight.BorderColour = c.NewValue;
            dropTint.Colour = c.NewValue;
        }, true);

        if (textDrop != null) textDrop.TextDropped += onTextDropped;
    }

    private bool isOver(Vector2 screenSpacePosition) =>
        State.Value == Visibility.Visible && card.ReceivePositionalInputAt(screenSpacePosition);

    protected override void Update() {
        base.Update();

        bool over = textDrop?.IsDragging == true && isOver(textDrop.DragPosition);
        dropHighlight.FadeTo(over ? 1 : 0, highlight_duration, Easing.OutQuint);
    }

    private void onTextDropped(string text, Vector2 position) {
        if (!isOver(position)) return;

        QueueEdits.ReplaceCurrent(pamello, QueueEdits.DroppedQueries(text));
    }

    protected override void Dispose(bool isDisposing) {
        if (textDrop != null) textDrop.TextDropped -= onTextDropped;
        base.Dispose(isDisposing);
    }
}
