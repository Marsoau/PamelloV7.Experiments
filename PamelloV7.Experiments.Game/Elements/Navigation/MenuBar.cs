using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Window;
using PamelloV7.Experiments.Game.Screens;

namespace PamelloV7.Experiments.Game.Elements.Navigation;

/// <summary>
/// Strip at the top of the app's content (scaled with it, on the window background), above the pages.
/// It isn't part of any page: it shows the tabs of whichever page is current, and on the right a close button
/// when that page can be closed. Opening / closing a page crossfades the strip to the new page's tabs.
/// </summary>
public partial class MenuBar : CompositeDrawable
{
    /// <summary>Gap around the strip's buttons: the same as the gap around the player card (which also makes the gap below).</summary>
    public const float GAP = 10;

    /// <summary>The gap above plus the buttons; the page below provides the gap under them.</summary>
    public const float HEIGHT = GAP + TitleBar.BUTTON_HEIGHT;

    private const double transition_duration = 300;

    private const float close_width = 28;

    [Resolved]
    private PageStack pages { get; set; } = null!;

    private Container tabsContainer = null!;
    private MenuButton closeButton = null!;

    public MenuBar() {
        RelativeSizeAxes = Axes.X;
        Height = HEIGHT;
        Padding = new MarginPadding { Top = GAP, Horizontal = GAP };
    }

    [BackgroundDependencyLoader]
    private void load() {
        InternalChildren = [
            tabsContainer = new Container { RelativeSizeAxes = Axes.Both },
            closeButton = new MenuButton(LineIcons.Create(LineIcon.Close), close_width)
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Alpha = 0,
                Action = () => pages.CurrentPage?.Close(),
            },
        ];
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        pages.CurrentPageChanged += showPage;
        showPage(pages.CurrentPage);
        FinishTransforms(true);
    }

    private void showPage(Page page) {
        foreach (var old in tabsContainer.Children)
            old.FadeOut(transition_duration, Easing.OutQuint).Expire();

        if (page != null)
            tabsContainer.Add(new TabRow(page).With(r => r.FadeInFromZero(transition_duration, Easing.OutQuint)));

        bool closable = page?.Closable == true;
        closeButton.FadeTo(closable ? 1 : 0, transition_duration, Easing.OutQuint);
        closeButton.Enabled.Value = closable;
    }

    protected override void Dispose(bool isDisposing) {
        if (pages != null)
            pages.CurrentPageChanged -= showPage;

        base.Dispose(isDisposing);
    }

    /// <summary>A page's tabs, each active while it's the page's current tab. Tapping the active one deselects it (when the page allows).</summary>
    private partial class TabRow : FillFlowContainer
    {
        // Bound copy: unbound when the row is disposed (after it fades out), so it doesn't keep the page alive.
        private readonly Bindable<PageTab> currentTab = new Bindable<PageTab>();

        public TabRow(Page page) {
            AutoSizeAxes = Axes.Both;
            Direction = FillDirection.Horizontal;
            Spacing = new Vector2(TitleBar.PADDING);

            currentTab.BindTo(page.CurrentTab);

            foreach (var tab in page.Tabs) {
                // Holding something dragged from another app over a tab opens it, to drop it there.
                var button = new MenuButton(tab.Title) { Action = () => page.Toggle(tab), SpringLoaded = true };
                currentTab.BindValueChanged(t => button.Active.Value = t.NewValue == tab, true);
                Add(button);
            }
        }
    }
}
