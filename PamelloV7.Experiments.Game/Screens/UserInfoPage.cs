using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// A user's info, opened over the main page and closed again. Placeholder tabs for now.
/// </summary>
public partial class UserInfoPage : Page
{
    public override bool Closable => true;

    /// <summary>The user shown. Anything displayed from it must follow its updates (watch it), never be copied once.</summary>
    public RemoteUser User { get; }

    public UserInfoPage(RemoteUser user)
        : base(
            new PageTab("Info", () => new PlaceholderSection("Info")),
            new PageTab("Songs", () => new PlaceholderSection("Songs"))) {
        User = user;
    }
}
