using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;

namespace PamelloV7.Experiments.Game.Elements;

/// <summary>
/// A button that clicks from touch directly, not only through osu!framework's touch-to-mouse emulation.
/// The emulation doesn't produce clicks while the window isn't active, and the game window is non-activating,
/// so it never is. Handling touch here also stops the emulated click, so a tap fires once.
/// </summary>
public abstract partial class TouchButton : Button
{
    /// <summary>Pointer (mouse or finger) went down on the button.</summary>
    protected virtual void OnPressed() { }

    /// <summary>Pointer (mouse or finger) was lifted, wherever it is now.</summary>
    protected virtual void OnReleased() { }

    protected override bool OnMouseDown(MouseDownEvent e) {
        OnPressed();
        return base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseUpEvent e) {
        OnReleased();
        base.OnMouseUp(e);
    }

    protected override bool OnTouchDown(TouchDownEvent e) {
        if (!Enabled.Value) return false;

        OnPressed();
        return true;
    }

    protected override void OnTouchUp(TouchUpEvent e) {
        OnReleased();

        // Like a mouse click: only fires if the finger is lifted while still over the button.
        if (Enabled.Value && ReceivePositionalInputAt(e.ScreenSpaceTouch.Position))
            TriggerClick();
    }
}
