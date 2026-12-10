using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Logging;
using osu.Framework.Platform;
using PamelloV7.Experiments.Game.Elements.Navigation;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Experiments.Game.Screens;

namespace PamelloV7.Experiments.Game;

public partial class ExperimentsGame : ExperimentsGameBase
{
    // Content size, in Windows-scaled pixels (on a 150% monitor the real window is 1.5x these): the menu strip, then
    // the 400x152 player component and the 20px actions strip 10px under it, with a 10px gap around them. Everything in
    // it is laid out at this size and scaled uniformly with the window. The title bar above it keeps its height (see
    // WindowSizing).
    public static readonly Size MinContentSize = new(420, (int)MenuBar.HEIGHT + 10 + 152 + 10 + (int)TitleBar.BUTTON_HEIGHT + 10);

    /// <summary>The app's pages (the main one, and popups opened over it).</summary>
    [Cached]
    private readonly PageStack pages = new PageStack { RelativeSizeAxes = Axes.Both };

    /// <summary>Text dragged onto the window from other apps.</summary>
    [Cached]
    private readonly ExternalTextDrop textDrop = new ExternalTextDrop();

    private FrameworkConfigManager frameworkConfig;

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

        IntPtr handle = NativeWindow.GetHandle(Host.Window);

        // Our own title bar replaces the native one. Done before sizing the window, so the sizes below are exact.
        if (!WindowChrome.Install(handle))
            Logger.Log("Couldn't replace the native title bar.", level: LogLevel.Important);

        // Minimum size, proportions, moving between monitors and maximising are all handled where Windows decides sizes.
        if (!WindowSizing.Install(handle, MinContentSize))
            Logger.Log("Couldn't apply the window's size rules.", level: LogLevel.Important);

        // osu!framework's own minimum (640x480 by default) would clamp the saved size; WindowSizing enforces ours instead.
        Host.Window.MinSize = System.Drawing.Size.Empty;

        stopReplacingOnMonitorChange(Host.Window);
        restoreSavedWindow(Host.Window);
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        // Touching/clicking the window won't take focus away from the app you're using, and it stays on top of it.
        if (!NativeWindow.MakeNonActivatingTopmost(Host.Window))
            Logger.Log("Couldn't make the window non-activating; touching it will take focus.", level: LogLevel.Important);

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

    /// <summary>The window size and position osu!framework saved last time, as they were before the window was created.</summary>
    private static (Size? Size, double? X, double? Y) savedWindow;

    /// <summary>
    /// Called before osu!framework loads its config and creates the window. Creating the window overwrites the saved size:
    /// it's created on the main monitor with a native title bar, then moved to its saved monitor, and when that monitor
    /// has another scale the frame changes thickness and eats into the window, which is then saved as its size
    /// (a few pixels smaller every launch). So read what was saved first.
    /// </summary>
    protected override Storage CreateStorage(GameHost host, Storage defaultStorage) {
        try {
            if (defaultStorage.Exists("framework.ini")) {
                using var reader = new StreamReader(defaultStorage.GetStream("framework.ini"));

                while (reader.ReadLine() is { } line) {
                    string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
                    if (parts.Length != 2) continue;

                    switch (parts[0]) {
                        case nameof(FrameworkSetting.WindowedSize):
                            string[] size = parts[1].Split('x');
                            if (size.Length == 2 && int.TryParse(size[0], CultureInfo.InvariantCulture, out int w) && int.TryParse(size[1], CultureInfo.InvariantCulture, out int h))
                                savedWindow.Size = new Size(w, h);
                            break;

                        case nameof(FrameworkSetting.WindowedPositionX):
                            if (double.TryParse(parts[1], CultureInfo.InvariantCulture, out double x)) savedWindow.X = x;
                            break;

                        case nameof(FrameworkSetting.WindowedPositionY):
                            if (double.TryParse(parts[1], CultureInfo.InvariantCulture, out double y)) savedWindow.Y = y;
                            break;
                    }
                }
            }
        }
        catch (Exception e) {
            Logger.Error(e, "Couldn't read the saved window size");
        }

        return base.CreateStorage(host, defaultStorage);
    }

    /// <summary>
    /// Puts the window back at its saved size and position (see <see cref="CreateStorage"/>), with the size fitted
    /// to the current proportions, minimum size and monitor (it's in pixels and may be from an older layout).
    /// </summary>
    private void restoreSavedWindow(IWindow window) {
        int displayIndex = displayIndexBindable(window) is { } bindable ? Convert.ToInt32(bindable.GetType().GetProperty("Value")?.GetValue(bindable)) : 0;
        var display = window.Displays.ElementAtOrDefault(displayIndex) ?? window.PrimaryDisplay;

        var bounds = display.Bounds;
        uint dpi = NativeWindow.GetDpiAt(new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));

        var saved = savedWindow.Size ?? frameworkConfig.Get<Size>(FrameworkSetting.WindowedSize);
        var fitted = WindowSizing.FitClientSize(saved.Width, dpi, display.UsableBounds.Size);

        // osu!framework re-places the window from these (position relative to the monitor, for the window's size).
        if (savedWindow.X is { } x) frameworkConfig.SetValue(FrameworkSetting.WindowedPositionX, x);
        if (savedWindow.Y is { } y) frameworkConfig.SetValue(FrameworkSetting.WindowedPositionY, y);
        frameworkConfig.SetValue(FrameworkSetting.WindowedSize, fitted);

        // It may have already placed the window, at the shrunk size. Later moves between monitors are handled by WindowSizing.
        WindowSizing.SetClientSize(fitted);
    }

    /// <summary>
    /// When osu!framework notices the window is on another monitor, it re-applies the window state: restores it,
    /// resizes it to the saved size and moves it to the saved position (relative to the new monitor). That fights moves
    /// between monitors (the window jumps after being let go). Windows and <see cref="WindowSizing"/> already put the
    /// window where it belongs, so only let it record which monitor the window is on (it's still saved for next time).
    /// </summary>
    private static void stopReplacingOnMonitorChange(IWindow window) {
        // Its only listener is the one that re-applies the window state; the monitor is still recorded through bindings.
        var bindable = displayIndexBindable(window);
        FieldInfo handlers = null;

        for (var type = bindable?.GetType(); type != null && handlers == null; type = type.BaseType)
            handlers = type.GetField("ValueChanged", BindingFlags.Instance | BindingFlags.NonPublic);

        if (handlers != null)
            handlers.SetValue(bindable, null);
        else
            Logger.Log("Couldn't stop osu!framework re-placing the window on monitor changes.", level: LogLevel.Important);
    }

    /// <summary>osu!framework's (private) bindable for the monitor the window is on, saved as <see cref="FrameworkSetting.LastDisplayDevice"/>.</summary>
    private static IBindable displayIndexBindable(IWindow window) {
        for (var type = window?.GetType(); type != null; type = type.BaseType) {
            if (type.GetField("windowDisplayIndexBindable", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(window) is IBindable bindable)
                return bindable;
        }

        return null;
    }
}