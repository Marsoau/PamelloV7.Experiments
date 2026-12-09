using System;
using osu.Framework.Screens;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>
/// The app's pages: the main page at the bottom, temporary pages opened over it (see <see cref="Page"/>).
/// Cached by the game, so anything can open a page.
/// </summary>
public partial class PageStack : ScreenStack
{
    /// <summary>The page shown changed (a page was opened or closed). Raised on the update thread.</summary>
    public event Action<Page> CurrentPageChanged;

    public Page CurrentPage => CurrentScreen as Page;

    public PageStack() {
        ScreenPushed += (_, page) => CurrentPageChanged?.Invoke(page as Page);
        ScreenExited += (_, page) => CurrentPageChanged?.Invoke(page as Page);
    }

    /// <summary>Opens <paramref name="page"/> over the current one.</summary>
    public void Open(Page page) => Push(page);
}
