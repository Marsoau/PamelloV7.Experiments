using System;
using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Screens;

namespace PamelloV7.Experiments.Game.Screens;

/// <summary>A tab of a <see cref="Page"/>: its title in the menu strip, and how to create its content.</summary>
public sealed class PageTab(string title, Func<SectionScreen> create)
{
    public string Title { get; } = title;

    internal SectionScreen Create() => create();
}

/// <summary>
/// A page of the app, on the <see cref="PageStack"/>: the main page at the bottom, temporary pages (e.g. a song's info)
/// pushed over it and closed again. This is real navigation, so pages are osu!framework screens: a closed page is
/// exited and unloaded, the page under it is suspended meanwhile and resumes as it was.
/// A page's content is its tabs: persistent sections (see <see cref="SectionScreen"/>), created when first shown.
/// The menu strip shows the current page's tabs, and a close button if <see cref="Closable"/>.
/// A page can also have a <see cref="Home"/> section, shown while no tab is selected: such a page starts with no tab
/// selected, and selecting the selected tab again deselects it.
/// </summary>
public abstract partial class Page : Screen
{
    private const double transition_duration = 300;

    public IReadOnlyList<PageTab> Tabs { get; }

    /// <summary>Shown while no tab is selected (not in the menu strip). Without it, a tab is always selected.</summary>
    public PageTab Home { get; }

    /// <summary>The tab shown; null for <see cref="Home"/>.</summary>
    public readonly Bindable<PageTab> CurrentTab = new Bindable<PageTab>();

    /// <summary>Whether the page can be closed (the main page can't).</summary>
    public virtual bool Closable => false;

    private readonly Container<SectionScreen> sectionContainer;
    private readonly Dictionary<PageTab, SectionScreen> sections = new Dictionary<PageTab, SectionScreen>();

    protected Page(params PageTab[] tabs)
        : this(tabs, null) {
    }

    protected Page(PageTab[] tabs, PageTab home) {
        Tabs = tabs;
        Home = home;
        CurrentTab.Value = home == null ? tabs[0] : null;

        InternalChild = sectionContainer = new Container<SectionScreen> { RelativeSizeAxes = Axes.Both };
    }

    /// <summary>Selects a tab, or deselects it if it's already selected and there's a <see cref="Home"/> to show instead.</summary>
    public void Toggle(PageTab tab) {
        if (CurrentTab.Value == tab && Home != null)
            CurrentTab.Value = null;
        else
            CurrentTab.Value = tab;
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        CurrentTab.BindValueChanged(tab => showTab(tab.NewValue), true);
    }

    /// <summary>Closes the page (if it's the current one), back to the page under it.</summary>
    public void Close() {
        if (Closable && this.IsCurrentScreen())
            this.Exit();
    }

    private void showTab(PageTab tab) {
        tab ??= Home;

        if (!sections.TryGetValue(tab, out var shown))
            sectionContainer.Add(sections[tab] = shown = tab.Create());

        foreach (var section in sections.Values) {
            if (section != shown)
                section.Hide();
        }

        shown.Show();
    }

    public override void OnEntering(ScreenTransitionEvent e) {
        base.OnEntering(e);
        this.FadeInFromZero(transition_duration, Easing.OutQuint);
    }

    public override void OnSuspending(ScreenTransitionEvent e) {
        base.OnSuspending(e);
        this.FadeOut(transition_duration, Easing.OutQuint);
    }

    public override void OnResuming(ScreenTransitionEvent e) {
        base.OnResuming(e);
        this.FadeIn(transition_duration, Easing.OutQuint);
    }

    public override bool OnExiting(ScreenExitEvent e) {
        this.FadeOut(transition_duration, Easing.OutQuint);
        return base.OnExiting(e);
    }
}
