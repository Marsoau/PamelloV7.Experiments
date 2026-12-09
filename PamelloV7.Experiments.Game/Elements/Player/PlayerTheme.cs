using osu.Framework.Bindables;
using osu.Framework.Graphics;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Live-changeable player colours, cached for the whole game (see <see cref="ExperimentsGameBase"/>).
/// Consumers keep their own bindable, bind it to these in their load method, and react in LoadComplete:
/// <code>
/// private readonly Bindable&lt;Colour4&gt; accent = new Bindable&lt;Colour4&gt;();
///
/// [BackgroundDependencyLoader]
/// private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);
///
/// protected override void LoadComplete() {
///     base.LoadComplete();
///     accent.BindValueChanged(c => thing.FadeColour(c.NewValue, PlayerTheme.TRANSITION_DURATION), true);
/// }
/// </code>
/// Setting <see cref="Accent"/>'s value then updates every accent-coloured element at once, while running.
/// </summary>
public class PlayerTheme
{
    /// <summary>How long elements take to fade to a changed theme colour.</summary>
    public const double TRANSITION_DURATION = 300;

    /// <summary>Highlight colour: user names, the slider knob, the time preview while seeking.</summary>
    public readonly Bindable<Colour4> Accent = new Bindable<Colour4>(PlayerColours.DefaultAccent);

    /// <summary>The lighter variant of an accent, for hover / pressed states.</summary>
    public static Colour4 Highlighted(Colour4 accent) => accent.Lighten(0.3f);
}
