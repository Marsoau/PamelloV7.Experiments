using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using PamelloV7.Experiments.Game.Components;
using PamelloV7.Experiments.Game.Elements.Player;
using PamelloV7.Experiments.Game.Screens;
using PamelloV7.Experiments.Game.Tests.Visual.Base;

namespace PamelloV7.Experiments.Game.Tests.Visual;

[TestFixture]
public partial class TestScenePlayerScreen : ExperimentsTestScene
{
    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    [Resolved]
    private PlayerTheme theme { get; set; } = null!;

    public TestScenePlayerScreen() {
        // Screens don't draw a background themselves (the game does, behind them).
        Add(new Box { RelativeSizeAxes = Axes.Both, Colour = PlayerColours.Background });
        Add(new PlayerScreen { State = { Value = Visibility.Visible } });
    }

    [Test]
    public void TestConnect() {
        AddStep("Connect", () => pamello.Client.ConnectAsync(PamelloServer.Url));
        AddUntilStep("Wait Connected", () => pamello.IsConnected.Value);
        AddStep("Authorize", () => pamello.Client.AuthorizeAsync(PamelloServer.Token));
        AddUntilStep("Wait Authorized", () => pamello.IsAuthorized.Value);
    }

    [Test]
    public void TestAccent() {
        AddStep("Accent: default red", () => theme.Accent.Value = PlayerColours.DefaultAccent);
        AddStep("Accent: blue", () => theme.Accent.Value = Colour4.FromHex("4A7BD0"));
        AddStep("Accent: green", () => theme.Accent.Value = Colour4.FromHex("4CAF6A"));
        AddStep("Accent: purple", () => theme.Accent.Value = Colour4.FromHex("9B59D0"));

        // Keeps the default accent's saturation/brightness, only turns the hue (0-360).
        var defaultHsv = PlayerColours.DefaultAccent.ToHSV();
        AddSliderStep("Accent hue", 0f, 360f, defaultHsv.X * 360, hue =>
            theme.Accent.Value = Colour4.FromHSV(hue / 360, defaultHsv.Y, defaultHsv.Z));
    }
}
