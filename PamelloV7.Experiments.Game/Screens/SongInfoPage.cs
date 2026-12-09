using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// A song's info, opened over the main page and closed again. Placeholder tabs for now.
/// </summary>
public partial class SongInfoPage : Page
{
    public override bool Closable => true;

    /// <summary>The song shown. Anything displayed from it must follow its updates (watch it), never be copied once.</summary>
    public RemoteSong Song { get; }

    public SongInfoPage(RemoteSong song)
        : base(
            new PageTab("Info", () => new PlaceholderSection("Info")),
            new PageTab("Episodes", () => new PlaceholderSection("Episodes"))) {
        Song = song;
    }
}
