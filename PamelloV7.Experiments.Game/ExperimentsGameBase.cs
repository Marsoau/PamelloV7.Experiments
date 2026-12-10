using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osuTK;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Graphics;
using PamelloV7.Experiments.Resources;

namespace PamelloV7.Experiments.Game;

public partial class ExperimentsGameBase : osu.Framework.Game
{
    // Anything in this class is shared between the test browser and the game implementation.
    // It allows for caching global dependencies that should be accessible to tests, or changing
    // the screen scaling for all components including the test browser and framework overlays.
    protected override Container<Drawable> Content { get; }

    // Shared Pamello client, resolvable from any screen or drawable via [Resolved].
    // Added to the game's outer content (not our scaled Content) so that replacing Content's children (e.g. `Child = screenStack`) doesn't dispose it.
    [Cached]
    protected readonly PamelloClientComponent Pamello = new();

    // Listening to the selected player through an internet speaker (the player strip's speaker toggle).
    [Cached]
    protected readonly SpeakerListener Speaker = new();

    // Live-changeable player colours (e.g. the accent), resolvable via [Resolved] / load parameters.
    [Cached]
    protected readonly PlayerTheme Theme = new();

    /// <param name="scaleContent">
    /// When true, content is scaled to fit a 1280x720 target resolution (bigger window = bigger UI).
    /// When false, content doesn't follow window size: 1 unit is always 1 Windows-scaled pixel
    /// (1 real pixel on a 100% monitor, 1.5 real pixels on a 150% one), regardless of window size.
    /// </param>
    protected ExperimentsGameBase(bool scaleContent = true)
    {
        base.Content.Add(Content = scaleContent
            ? new DrawSizePreservingFillContainer
            {
                // You may want to change TargetDrawSize to your "default" resolution, which will decide how things scale and position when using absolute coordinates.
                TargetDrawSize = new Vector2(1280, 720)
            }
            : new DisplayScaleContainer());
    }

    /// <summary>
    /// Fills the window and scales its content by the current monitor's DPI scale,
    /// so sizes look the same on every monitor while still rendering at full resolution.
    /// </summary>
    private partial class DisplayScaleContainer : Container
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        public DisplayScaleContainer() {
            RelativeSizeAxes = Axes.Both;
        }

        protected override void Update() {
            base.Update();

            float scale = NativeWindow.GetDpiScale(host.Window);

            Scale = new Vector2(scale);
            Size = new Vector2(1 / scale);
        }
    }

    private DependencyContainer dependencies;

    protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent) =>
        dependencies = new DependencyContainer(base.CreateChildDependencies(parent));

    [BackgroundDependencyLoader]
    private void Load(FrameworkConfigManager config) {
        base.Content.Add(Pamello);
        base.Content.Add(Speaker);

        // Shared store for cover images (texture + accent colour), resolvable via [Resolved].
        dependencies.Cache(new CoverStore(Host));

        Resources.AddStore(new DllResourceStore(typeof(ExperimentsResources).Assembly));

        AddFont(Resources, @"Fonts/Torus/Torus-Regular");
        AddFont(Resources, @"Fonts/Torus/Torus-Light");
        AddFont(Resources, @"Fonts/Torus/Torus-SemiBold");
        AddFont(Resources, @"Fonts/Torus/Torus-Bold");

        AddFont(Resources, @"Fonts/Torus-Alternate/Torus-Alternate-Regular");
        AddFont(Resources, @"Fonts/Torus-Alternate/Torus-Alternate-Light");
        AddFont(Resources, @"Fonts/Torus-Alternate/Torus-Alternate-SemiBold");
        AddFont(Resources, @"Fonts/Torus-Alternate/Torus-Alternate-Bold");

        AddFont(Resources, @"Fonts/Inter/Inter-Regular");
        AddFont(Resources, @"Fonts/Inter/Inter-RegularItalic");
        AddFont(Resources, @"Fonts/Inter/Inter-Light");
        AddFont(Resources, @"Fonts/Inter/Inter-LightItalic");
        AddFont(Resources, @"Fonts/Inter/Inter-SemiBold");
        AddFont(Resources, @"Fonts/Inter/Inter-SemiBoldItalic");
        AddFont(Resources, @"Fonts/Inter/Inter-Bold");
        AddFont(Resources, @"Fonts/Inter/Inter-BoldItalic");

        AddFont(Resources, @"Fonts/Noto/Noto-Basic");
        AddFont(Resources, @"Fonts/Noto/Noto-Bopomofo");
        AddFont(Resources, @"Fonts/Noto/Noto-CJK-Basic");
        AddFont(Resources, @"Fonts/Noto/Noto-CJK-Compatibility");
        AddFont(Resources, @"Fonts/Noto/Noto-Hangul");
        AddFont(Resources, @"Fonts/Noto/Noto-Thai");

        AddFont(Resources, @"Fonts/Venera/Venera-Light");
        AddFont(Resources, @"Fonts/Venera/Venera-Bold");
        AddFont(Resources, @"Fonts/Venera/Venera-Black");

        config.SetValue(FrameworkSetting.ShowUnicode, true);
    }
}
