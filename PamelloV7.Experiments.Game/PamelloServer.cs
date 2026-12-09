namespace PamelloV7.Experiments.Game;

/// <summary>
/// Pamello server the app (and visual tests that need a live connection) connect to.
/// The token lives in PamelloServer.Token.cs, which is git-ignored (this repository is public). Create it with:
/// <code>
/// namespace PamelloV7.Experiments.Game;
/// public static partial class PamelloServer { public static readonly System.Guid Token = System.Guid.Parse("..."); }
/// </code>
/// </summary>
public static partial class PamelloServer
{
    public const string Url = "http://192.168.0.100:41630";
}
