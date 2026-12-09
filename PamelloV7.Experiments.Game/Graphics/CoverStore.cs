using System.Collections.Concurrent;
using System.Threading.Tasks;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;

namespace PamelloV7.Experiments.Game.Graphics;

/// <summary>
/// Loads cover images from http(s) URLs. Each image is downloaded and decoded once: its pixels give both the
/// texture and an accent colour (<see cref="AccentExtractor"/>), worked out off the update thread. Results are cached per URL.
/// </summary>
public class CoverStore
{
    /// <param name="Texture">The image.</param>
    /// <param name="Accent">Colour picked from the image, or null if it has none worth using.</param>
    public record Cover(Texture Texture, Colour4? Accent);

    private readonly IRenderer renderer;
    private readonly IResourceStore<TextureUpload> uploads;

    // Failed loads are cached too (as null), so a missing image isn't requested again and again.
    private readonly ConcurrentDictionary<string, Task<Cover>> cache = new();

    public CoverStore(GameHost host) {
        renderer = host.Renderer;
        uploads = host.CreateTextureLoaderStore(new OnlineStore());
    }

    /// <returns>The cover, or null if it couldn't be loaded.</returns>
    public Task<Cover> GetAsync(string url) => cache.GetOrAdd(url, load);

    private async Task<Cover> load(string url) {
        var upload = await uploads.GetAsync(url).ConfigureAwait(false);
        if (upload == null) return null;

        // Read the pixels before handing them to the texture (which takes ownership of the upload).
        var accent = AccentExtractor.FromPixels(upload.Data, upload.Width, upload.Height);

        var texture = renderer.CreateTexture(upload.Width, upload.Height);
        texture.SetData(upload);

        return new Cover(texture, accent);
    }
}
