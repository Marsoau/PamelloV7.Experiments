namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The app's main page, always at the bottom of the <see cref="PageStack"/>: the player and the queue, and with no tab
/// selected (how it starts), the list of players to pick from.
/// </summary>
public partial class MainPage : Page
{
    public MainPage()
        : base([
            new PageTab("Player", () => new PlayerScreen()),
            new PageTab("Queue", () => new QueueScreen()),
        ], new PageTab("Players", () => new PlayersScreen())) {
    }
}
