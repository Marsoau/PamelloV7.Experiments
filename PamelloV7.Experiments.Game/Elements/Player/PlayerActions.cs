using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// A strip of actions under the player card, in the queue modes' toggle style but left-aligned rather than stretched:
/// each button is as wide as a queue mode button at the card's width (four to a row).
/// Inactive while no player is selected. The speaker toggle listens to the player in the app (<see cref="SpeakerListener"/>).
/// </summary>
public partial class PlayerActions : CompositeDrawable
{
    private const float spacing = 6;

    /// <summary>A queue mode button's width when four share the card's width.</summary>
    public const float BUTTON_WIDTH = (PlayerComponent.WIDTH - 3 * spacing) / 4;

    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    [Resolved]
    private SpeakerListener speakerListener { get; set; } = null!;

    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly IBindable<bool> listening = new Bindable<bool>();

    private readonly WindowButton speaker;

    public PlayerActions() {
        AutoSizeAxes = Axes.Both;

        InternalChild = new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(spacing),
            Children = [
                speaker = new WindowButton(LineIcon.Speaker)
                {
                    Width = BUTTON_WIDTH,
                    PositiveWhenActive = true,
                    Action = () => speakerListener.Toggle(),
                },
            ],
        };
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Lit only while the player's audio is actually playing here (not when asked to).
        listening.BindTo(speakerListener.Listening);
        listening.BindValueChanged(on => speaker.Active.Value = on.NewValue, true);

        selectedPlayer.BindTo(pamello.SelectedPlayer);
        selectedPlayer.BindValueChanged(p => Schedule(() => speaker.Enabled.Value = p.NewValue != null), true);
    }
}
