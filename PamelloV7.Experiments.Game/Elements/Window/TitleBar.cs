using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Platform;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;
using WindowState = osu.Framework.Platform.WindowState;

namespace PamelloV7.Experiments.Game.Elements.Window;

/// <summary>
/// The window's title bar, drawn by the game (the native one is removed by <see cref="WindowChrome"/>).
/// Same look as the player's controls row: card colour, 20px rounded buttons with 6px around them.
/// On the left is the pin toggle (on top + doesn't take focus, or a normal window); on the right minimise / maximise / close.
/// Everything between them is the caption: Windows drags / maximises the window from it.
/// </summary>
public partial class TitleBar : CompositeDrawable
{
    /// <summary>
    /// Visual height, including Windows' top resize border (a strip just above the game's area, in the same colour).
    /// The part drawn by the game is this minus that border, so the space above and below the buttons stays even.
    /// </summary>
    public const float HEIGHT = BUTTON_HEIGHT + PADDING * 2;

    public const float BUTTON_HEIGHT = 20;
    public const float PADDING = 6;

    [Resolved]
    private GameHost host { get; set; } = null!;

    private FillFlowContainer buttons = null!;
    private WindowButton maximiseButton = null!;
    private WindowButton pinButton = null!;

    /// <summary>Pinned: on top and never takes focus; unpinned: a normal window (see <see cref="NativeWindow.SetPinned"/>). It starts pinned (see <see cref="NativeWindow.MakeNonActivatingTopmost"/>).</summary>
    public readonly BindableBool Pinned = new BindableBool(true);

    public TitleBar() {
        RelativeSizeAxes = Axes.X;
        Height = HEIGHT;
    }

    [BackgroundDependencyLoader]
    private void load() {
        InternalChildren = [
            new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PlayerColours.Card,
            },
            pinButton = new WindowButton(WindowButtonIcon.Pin)
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Margin = new MarginPadding { Left = PADDING, Bottom = PADDING },
                Action = () => Pinned.Toggle(),
            },
            buttons = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Margin = new MarginPadding { Right = PADDING, Bottom = PADDING },
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(PADDING),
                Children = [
                    new WindowButton(WindowButtonIcon.Minimise)
                    {
                        Action = () => host.Window.WindowState = WindowState.Minimised,
                    },
                    maximiseButton = new WindowButton(WindowButtonIcon.Maximise)
                    {
                        Action = () => host.Window.WindowState = host.Window.WindowState == WindowState.Maximised
                            ? WindowState.Normal
                            : WindowState.Maximised,
                    },
                    new WindowButton(WindowButtonIcon.Close)
                    {
                        Action = () => host.Exit(),
                    },
                ],
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        pinButton.Active.BindTo(Pinned);
        Pinned.BindValueChanged(pinned => NativeWindow.SetPinned(host.Window, pinned.NewValue));
    }

    /// <summary>The part of <see cref="HEIGHT"/> the game draws, given Windows' top border (physical px) and the DPI scale.</summary>
    public static float DrawnHeight(int topBorderPixels, float dpiScale) =>
        Math.Max(BUTTON_HEIGHT + PADDING, HEIGHT - topBorderPixels / dpiScale);

    protected override void Update() {
        base.Update();

        // The border strip above us acts as our top padding; buttons sit 6px from the bottom.
        Height = DrawnHeight(WindowChrome.TopBorderHeight, NativeWindow.GetDpiScale(host.Window));

        maximiseButton.Icon = host.Window?.WindowState == WindowState.Maximised ? WindowButtonIcon.Restore : WindowButtonIcon.Maximise;

        // Screen space here = the window's client pixels. The caption is the bar between the buttons (minus a gap next to them).
        float gap = PADDING * (ScreenSpaceDrawQuad.Width / DrawWidth);
        WindowChrome.Publish(
            (int)Math.Round(ScreenSpaceDrawQuad.BottomLeft.Y),
            (int)Math.Ceiling(pinButton.ScreenSpaceDrawQuad.TopRight.X + gap),
            (int)Math.Floor(buttons.ScreenSpaceDrawQuad.TopLeft.X - gap));
    }
}
