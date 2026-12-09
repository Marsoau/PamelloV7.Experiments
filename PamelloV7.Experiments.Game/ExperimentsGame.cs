using System;
using System.Drawing;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Logging;
using PamelloV7.Experiments.Game.Elements.Navigation;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Experiments.Game.Screens;

namespace PamelloV7.Experiments.Game;

public partial class ExperimentsGame : ExperimentsGameBase
{
    // Content size, in Windows-scaled pixels (on a 150% monitor the real window is 1.5x these): the menu strip, then
    // the 400x152 player component with a 10px gap around it. Everything in it is laid out at this size and scaled
    // uniformly with the window, up to 4x. The title bar above it keeps its height (see windowSize).
    public static readonly Size MinContentSize = new(420, (int)MenuBar.HEIGHT + 172);
    public static readonly Size MaxContentSize = new(MinContentSize.Width * 4, MinContentSize.Height * 4);

    /// <summary>The app's pages (the main one, and popups opened over it).</summary>
    [Cached]
    private readonly PageStack pages = new PageStack { RelativeSizeAxes = Axes.Both };

    /// <summary>Text dragged onto the window from other apps.</summary>
    [Cached]
    private readonly ExternalTextDrop textDrop = new ExternalTextDrop();

    private FrameworkConfigManager frameworkConfig;

    // DPI scale the window limits/size were last applied for; null until first applied.
    private float? appliedDpiScale;

    // No 720p-based scaling: sizes stay in (Windows-scaled) pixels however big or small the window is.
    public ExperimentsGame()
        : base(scaleContent: false) {
    }

    [BackgroundDependencyLoader]
    private void Load(FrameworkConfigManager config) {
        frameworkConfig = config;

        // Title bar on top (window chrome, its height follows Windows' border strip above it), then the app's content:
        // laid out at the minimum content size and scaled uniformly to fill the window (the app-wide scaling).
        // The background is behind the pages, so opening / closing pages and switching tabs only crossfades content.
        Child = new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            RowDimensions = [
                new Dimension(GridSizeMode.AutoSize),
                new Dimension(),
            ],
            Content = new[]
            {
                new Drawable[] { new TitleBar() },
                new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = [
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = PlayerColours.Background,
                            },
                            new DrawSizePreservingFillContainer
                            {
                                TargetDrawSize = new osuTK.Vector2(MinContentSize.Width, MinContentSize.Height),
                                Strategy = DrawSizePreservationStrategy.Minimum,
                                Child = new GridContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    RowDimensions = [
                                        new Dimension(GridSizeMode.AutoSize),
                                        new Dimension(),
                                    ],
                                    Content = new[]
                                    {
                                        new Drawable[] { new MenuBar() },
                                        new Drawable[] { pages },
                                    },
                                },
                            },
                        ],
                    },
                },
            },
        };
        Add(textDrop);

        // Our own title bar replaces the native one. Done before sizing the window, so the sizes below are exact.
        if (!WindowChrome.Install(NativeWindow.GetHandle(Host.Window)))
            Logger.Log("Couldn't replace the native title bar.", level: LogLevel.Important);

        updateWindowForDpi();
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Touching/clicking the window won't take focus away from the app you're using, and it stays on top of it.
        if (!NativeWindow.MakeNonActivatingTopmost(Host.Window))
            Logger.Log("Couldn't make the window non-activating; touching it will take focus.", level: LogLevel.Important);

        // After the user drags the window, save where it really ended up before osu!framework re-places it (see keepWindowWhereItIs).
        if (WindowMessageHook.Install(NativeWindow.GetHandle(Host.Window))) {
            WindowMessageHook.MoveSizeEnded += () => {
                if (NativeWindow.GetClientScreenBounds(Host.Window) is { } client)
                    keepWindowWhereItIs(Host.Window, client.Size);
            };
        }

        // Resizing keeps the content's proportions (the title bar's height doesn't count), so it never gets abnormally long or tall.
        if (!WindowAspectRatioLock.Install(NativeWindow.GetHandle(Host.Window), (float)MinContentSize.Width / MinContentSize.Height,
                () => WindowChrome.CaptionHeight))
            Logger.Log("Couldn't lock the window's aspect ratio.", level: LogLevel.Important);

        // Touches go straight to the game instead of also being turned into mouse input, so the cursor doesn't jump to the finger.
        if (!NativeTouchInput.Install(Host))
            Logger.Log("Couldn't take over touch input; touching the window will move the cursor.", level: LogLevel.Important);

        // osu!framework only passes on dropped files; text (e.g. a query dragged into the queue) is watched for separately.
        if (!ExternalTextDrop.Install(NativeWindow.GetHandle(Host.Window)))
            Logger.Log("Couldn't watch for text dropped onto the window.", level: LogLevel.Important);

        pages.Push(new MainPage());

        connectToPamello();
    }

    private async void connectToPamello() {
        try {
            Logger.Log($"Connecting to Pamello at {PamelloServer.Url}...");
            await Pamello.Client.ConnectAsync(PamelloServer.Url);

            bool authorized = await Pamello.Client.AuthorizeAsync(PamelloServer.Token);
            Logger.Log(authorized ? "Pamello: connected and authorized" : "Pamello: connected, but authorization was rejected",
                level: authorized ? LogLevel.Verbose : LogLevel.Important);
        }
        catch (Exception e) {
            Logger.Error(e, "Pamello: couldn't connect");
        }
    }

    protected override void Update() {
        base.Update();

        // Picks up the window being moved to a monitor with a different scale.
        updateWindowForDpi();
    }

    private void updateWindowForDpi() {
        if (Host?.Window is not { } window) return;

        float scale = NativeWindow.GetDpiScale(window);
        if (scale == appliedDpiScale) return;

        // Wait until the user lets go of the window: changing the limits mid-drag makes osu!framework
        // re-place the window relative to the monitor it was on before the drag.
        if (appliedDpiScale != null && WindowMessageHook.InMoveSizeLoop) return;

        Size min = windowSize(MinContentSize, scale);
        Size max = windowSize(MaxContentSize, scale);

        if (appliedDpiScale != null)
            keepWindowWhereItIs(window, clamp(frameworkConfig.Get<Size>(FrameworkSetting.WindowedSize), min, max));

        // Window throws if min > max at any point, so order the updates by direction.
        if (scale > (appliedDpiScale ?? 0)) {
            window.MaxSize = max;
            window.MinSize = min;
        }
        else {
            window.MinSize = min;
            window.MaxSize = max;
        }

        // First time: always start at the minimum size instead of the last saved one.
        // On later monitor changes only the limits are updated; resizing the window ourselves
        // fights the OS's own resize and can push the window back across the monitor edge.
        if (appliedDpiScale is null)
            frameworkConfig.SetValue(FrameworkSetting.WindowedSize, min);

        appliedDpiScale = scale;
    }

    /// <summary>
    /// osu!framework re-places the window from its saved position (stored relative to the monitor it believes the window
    /// is on) whenever it re-applies the window state: when it notices the window moved to another monitor, or when new
    /// size limits force a resize. During a drag it doesn't get to update that saved position, so on release it would put
    /// the window at the old spot (on the new or even the previous monitor). Make the saved position and monitor match
    /// where the window actually is, for a window of <paramref name="newSize"/>, so re-placing keeps the top-left corner put.
    /// </summary>
    private void keepWindowWhereItIs(osu.Framework.Platform.IWindow window, Size newSize) {
        if (NativeWindow.GetClientScreenBounds(window) is not { } client) return;

        var center = new Point(client.X + client.Width / 2, client.Y + client.Height / 2);
        var display = window.Displays.FirstOrDefault(d => d.Bounds.Contains(center));
        if (display == null) return;

        var bounds = display.Bounds;
        frameworkConfig.SetValue(FrameworkSetting.WindowedPositionX,
            bounds.Width > newSize.Width ? (double)(client.X - bounds.X) / (bounds.Width - newSize.Width) : 0);
        frameworkConfig.SetValue(FrameworkSetting.WindowedPositionY,
            bounds.Height > newSize.Height ? (double)(client.Y - bounds.Y) / (bounds.Height - newSize.Height) : 0);

        if (window.CurrentDisplayBindable.Value?.Index != display.Index)
            window.CurrentDisplayBindable.Value = display;
    }

    /// <summary>
    /// Window client size (physical px) for a content size: content scaled by DPI, plus the part of the title bar
    /// the game draws (Windows' border strip above the client area makes up the rest of it).
    /// </summary>
    private static Size windowSize(Size content, float scale) {
        var size = scaled(content, scale);
        int titleBar = (int)MathF.Round(TitleBar.DrawnHeight(WindowChrome.TopBorderHeight, scale) * scale);
        return new Size(size.Width, size.Height + titleBar);
    }

    private static Size scaled(Size size, float scale) =>
        new((int)MathF.Round(size.Width * scale), (int)MathF.Round(size.Height * scale));

    private static Size clamp(Size size, Size min, Size max) =>
        new(Math.Clamp(size.Width, min.Width, max.Width), Math.Clamp(size.Height, min.Height, max.Height));
}
