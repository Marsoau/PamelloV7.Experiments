using System;
using osu.Framework.Graphics;
using SixLabors.ImageSharp.PixelFormats;

namespace PamelloV7.Experiments.Game.Graphics;

/// <summary>
/// Picks an accent colour from an image, locally (no services): the image's most prominent vivid hue,
/// adjusted to stay readable on the player's dark UI. Pixels come from osu!framework's own decoding (ImageSharp).
/// </summary>
public static class AccentExtractor
{
    private const int hue_bins = 36;          // 10° each
    private const int target_samples = 10000; // big covers are sampled on a grid

    // Pixels that don't count: too grey or too dark to carry a hue.
    private const float min_saturation = 0.2f;
    private const float min_value = 0.18f;

    /// <summary>Below this share of the sampled pixels' weight, the image is treated as having no real colour.</summary>
    private const float min_coverage = 0.01f;

    // Final accent range: vivid enough to be a highlight, bright enough for 12px text on the dark panels.
    private const float accent_min_saturation = 0.40f;
    private const float accent_max_saturation = 0.85f;
    private const float accent_min_value = 0.68f;
    private const float accent_max_value = 0.88f;

    /// <returns>The accent, or null if the image has no colour worth using (e.g. greyscale).</returns>
    public static Colour4? FromPixels(ReadOnlySpan<Rgba32> pixels, int width, int height) {
        if (width <= 0 || height <= 0 || pixels.Length < width * height) return null;

        int step = Math.Max(1, (int)MathF.Sqrt((float)width * height / target_samples));

        var weights = new float[hue_bins];
        var red = new float[hue_bins];
        var green = new float[hue_bins];
        var blue = new float[hue_bins];
        int samples = 0;

        for (int y = 0; y < height; y += step) {
            var row = pixels.Slice(y * width, width);

            for (int x = 0; x < width; x += step) {
                var p = row[x];
                if (p.A < 128) continue;

                samples++;

                float r = p.R / 255f, g = p.G / 255f, b = p.B / 255f;
                toHsv(r, g, b, out float h, out float s, out float v);
                if (s < min_saturation || v < min_value) continue;

                // Vivid and bright pixels count the most.
                float weight = s * s * v;
                int bin = Math.Min((int)(h * hue_bins), hue_bins - 1);

                weights[bin] += weight;
                red[bin] += r * weight;
                green[bin] += g * weight;
                blue[bin] += b * weight;
            }
        }

        if (samples == 0) return null;

        // Strongest hue, smoothed with its neighbours so a hue split across two bins isn't penalised.
        int best = -1;
        float bestScore = 0;

        for (int i = 0; i < hue_bins; i++) {
            float score = weights[i] + 0.5f * (weights[(i + hue_bins - 1) % hue_bins] + weights[(i + 1) % hue_bins]);

            if (score > bestScore) {
                bestScore = score;
                best = i;
            }
        }

        if (best < 0 || bestScore / samples < min_coverage) return null;

        // Average colour of the winning hue and its neighbours.
        float w = 0, rs = 0, gs = 0, bs = 0;

        foreach (int i in new[] { (best + hue_bins - 1) % hue_bins, best, (best + 1) % hue_bins }) {
            w += weights[i];
            rs += red[i];
            gs += green[i];
            bs += blue[i];
        }

        toHsv(rs / w, gs / w, bs / w, out float hue, out float sat, out float val);

        return Colour4.FromHSV(hue,
            Math.Clamp(sat, accent_min_saturation, accent_max_saturation),
            Math.Clamp(val, accent_min_value, accent_max_value));
    }

    /// <summary>RGB (0-1) to HSV, all 0-1.</summary>
    private static void toHsv(float r, float g, float b, out float h, out float s, out float v) {
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float delta = max - min;

        v = max;
        s = max <= 0 ? 0 : delta / max;

        if (delta <= 0) {
            h = 0;
            return;
        }

        if (max == r) h = (g - b) / delta % 6;
        else if (max == g) h = (b - r) / delta + 2;
        else h = (r - g) / delta + 4;

        h /= 6;
        if (h < 0) h += 1;
    }
}
