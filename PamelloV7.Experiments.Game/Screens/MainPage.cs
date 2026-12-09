namespace PamelloV7.Experiments.Game.Screens;

/// <summary>The app's main page, always at the bottom of the <see cref="PageStack"/>: the player and the queue.</summary>
public partial class MainPage : Page
{
    public MainPage()
        : base(
            new PageTab("Player", () => new PlayerScreen()),
            new PageTab("Queue", () => new PlaceholderSection("Queue"))) {
    }
}
