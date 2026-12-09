using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Logging;
using PamelloV7.Experiments.Game.Graphics;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Figma "Cover Container": 100x100, radius 7, image cropped to fill. Shows a plain raised square without a cover.
/// </summary>
public partial class SongCover : CompositeDrawable
{
    private const float fade_duration = 200;

    /// <summary>
    /// Accent colour picked from the shown cover; null without a cover or if it has no colour worth using.
    /// While a new cover loads, the previous one's accent stays.
    /// </summary>
    public readonly Bindable<Colour4?> Accent = new Bindable<Colour4?>();

    [Resolved]
    private CoverStore covers { get; set; } = null!;

    private Sprite current;
    private string currentUrl;

    /// <param name="size">Width and height (the player's is 100).</param>
    /// <param name="cornerRadius">Corner rounding (the player's is 7).</param>
    public SongCover(float size = 100, float cornerRadius = 7) {
        Size = new osuTK.Vector2(size);
        Masking = true;
        CornerRadius = cornerRadius;

        InternalChild = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Colour = PlayerColours.Raised,
        };
    }

    /// <summary>Shows the image at <paramref name="url"/>, or the empty square for null/empty.</summary>
    public async void SetCover(string url) {
        url = absolute(url);
        if (url == currentUrl) return;

        currentUrl = url;

        current?.FadeOut(fade_duration).Expire();
        current = null;

        if (url == null) {
            Accent.Value = null;
            return;
        }

        CoverStore.Cover cover = null;

        try {
            cover = await covers.GetAsync(url);

            // YouTube doesn't have a max-res thumbnail for every video, but always has the "hq" one.
            if (cover == null && url.Contains("img.youtube.com", StringComparison.OrdinalIgnoreCase) && url.Contains("/maxresdefault."))
                cover = await covers.GetAsync(url.Replace("/maxresdefault.", "/hqdefault."));
        }
        catch (Exception e) {
            Logger.Error(e, $"Couldn't load cover {url}");
        }

        Schedule(() => {
            // A different cover may have been requested while this one was loading.
            if (url != currentUrl) return;

            Accent.Value = cover?.Accent;
            if (cover == null) return;

            AddInternal(current = new Sprite
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                FillMode = FillMode.Fill,
                Texture = cover.Texture,
                Alpha = 0,
            });
            current.FadeIn(fade_duration);
        });
    }

    /// <summary>Covers may come as paths on the Pamello server rather than full URLs.</summary>
    private static string absolute(string url) {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)) return url;

        return new Uri(new Uri(PamelloServer.Url), url).ToString();
    }
}
