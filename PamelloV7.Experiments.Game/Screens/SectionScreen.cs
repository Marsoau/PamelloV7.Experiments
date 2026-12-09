using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// A tab of a <see cref="Page"/> (player, queue, a song's info, ...), switched with the menu strip.
/// Deliberately not an osu!framework <see cref="osu.Framework.Screens.Screen"/>: screens are for navigation where
/// leaving a screen ends it (an exited screen can never be shown again; pages use that). Tabs are persistent instead, so each
/// one is created once, stays loaded, and is only shown / hidden (osu!framework's <see cref="VisibilityContainer"/>).
/// While hidden it keeps updating (<see cref="Drawable.AlwaysPresent"/>), so it's already up to date when shown again
/// instead of catching up with animations, but it doesn't take any input.
/// </summary>
public abstract partial class SectionScreen : VisibilityContainer
{
    private const double transition_duration = 300;

    protected SectionScreen() {
        RelativeSizeAxes = Axes.Both;
        AlwaysPresent = true;
    }

    public override bool PropagatePositionalInputSubTree => State.Value == Visibility.Visible && base.PropagatePositionalInputSubTree;

    public override bool PropagateNonPositionalInputSubTree => State.Value == Visibility.Visible && base.PropagateNonPositionalInputSubTree;

    protected override void PopIn() => this.FadeIn(transition_duration, Easing.OutQuint);

    protected override void PopOut() => this.FadeOut(transition_duration, Easing.OutQuint);
}
