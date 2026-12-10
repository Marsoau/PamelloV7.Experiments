using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace PamelloV7.Experiments.Game.Elements;

public enum LineIcon
{
    Minimise,
    Maximise,
    Restore,
    Close,
    Pin,

    // Queue modes.
    Shuffle,
    Reverse,
    NoLeftovers,
    FeedRandom,

    // Player actions.
    Speaker,
}

/// <summary>
/// The app's icons: drawn from thin strokes with round ends (which also round the corners where strokes meet),
/// so they all look soft and alike. About 9x9, centred; coloured by setting the returned drawable's colour.
/// (Play / pause is its own morphing icon: <see cref="PlayPauseIcon"/>.)
/// </summary>
public static class LineIcons
{
    /// <summary>The usual stroke width (title bar, menu strip).</summary>
    public const float STROKE = 1.25f;

    /// <summary>A bolder stroke, matching Inter SemiBold 12 text next to it (the player's buttons).</summary>
    public const float BOLD_STROKE = 1.75f;

    public static Drawable Create(LineIcon icon, float stroke = STROKE) => icon switch
    {
        LineIcon.Minimise => lines(stroke,
            (new Vector2(-4.5f, 0), new Vector2(4.5f, 0))),

        LineIcon.Maximise => lines(stroke,
            (new Vector2(-4, -4), new Vector2(4, -4)),
            (new Vector2(4, -4), new Vector2(4, 4)),
            (new Vector2(4, 4), new Vector2(-4, 4)),
            (new Vector2(-4, 4), new Vector2(-4, -4))),

        // Front square bottom-left; of the back square only the parts not behind the front one.
        LineIcon.Restore => lines(stroke,
            (new Vector2(-4.25f, -2.25f), new Vector2(2.25f, -2.25f)),
            (new Vector2(2.25f, -2.25f), new Vector2(2.25f, 4.25f)),
            (new Vector2(2.25f, 4.25f), new Vector2(-4.25f, 4.25f)),
            (new Vector2(-4.25f, 4.25f), new Vector2(-4.25f, -2.25f)),
            (new Vector2(-2.25f, -2.25f), new Vector2(-2.25f, -4.25f)),
            (new Vector2(-2.25f, -4.25f), new Vector2(4.25f, -4.25f)),
            (new Vector2(4.25f, -4.25f), new Vector2(4.25f, 2.25f)),
            (new Vector2(4.25f, 2.25f), new Vector2(2.25f, 2.25f))),

        // Push pin: a trapezoid body (narrow top, wide bottom) and a needle half its height.
        LineIcon.Pin => lines(stroke,
            (new Vector2(-1.75f, -4.5f), new Vector2(1.75f, -4.5f)),
            (new Vector2(1.75f, -4.5f), new Vector2(3.75f, 1.5f)),
            (new Vector2(3.75f, 1.5f), new Vector2(-3.75f, 1.5f)),
            (new Vector2(-3.75f, 1.5f), new Vector2(-1.75f, -4.5f)),
            (new Vector2(0, 1.5f), new Vector2(0, 4.5f))),

        // Random: two crossing paths, arrowheads on the right.
        LineIcon.Shuffle => lines(stroke,
            (new Vector2(-4.5f, 3), new Vector2(-1.5f, 3)),
            (new Vector2(-1.5f, 3), new Vector2(1.5f, -3)),
            (new Vector2(1.5f, -3), new Vector2(4.5f, -3)),
            (new Vector2(-4.5f, -3), new Vector2(-1.5f, -3)),
            (new Vector2(-1.5f, -3), new Vector2(1.5f, 3)),
            (new Vector2(1.5f, 3), new Vector2(4.5f, 3)),
            (new Vector2(3, -4.5f), new Vector2(4.5f, -3)),
            (new Vector2(4.5f, -3), new Vector2(3, -1.5f)),
            (new Vector2(3, 1.5f), new Vector2(4.5f, 3)),
            (new Vector2(4.5f, 3), new Vector2(3, 4.5f))),

        // Reversed: an arrow pointing back.
        LineIcon.Reverse => lines(stroke,
            (new Vector2(4.5f, 0), new Vector2(-4.5f, 0)),
            (new Vector2(-4.5f, 0), new Vector2(-1.5f, -3)),
            (new Vector2(-4.5f, 0), new Vector2(-1.5f, 3))),

        // No leftovers (played entries are removed): a bin.
        LineIcon.NoLeftovers => lines(stroke,
            (new Vector2(-4.5f, -3), new Vector2(4.5f, -3)),
            (new Vector2(-1.5f, -4.5f), new Vector2(1.5f, -4.5f)),
            (new Vector2(-3.25f, -3), new Vector2(-2.5f, 4.5f)),
            (new Vector2(-2.5f, 4.5f), new Vector2(2.5f, 4.5f)),
            (new Vector2(2.5f, 4.5f), new Vector2(3.25f, -3))),

        // Feed random (random songs are added when the queue runs out): a die.
        LineIcon.FeedRandom => lines(stroke,
            (new Vector2(-4.25f, -4.25f), new Vector2(4.25f, -4.25f)),
            (new Vector2(4.25f, -4.25f), new Vector2(4.25f, 4.25f)),
            (new Vector2(4.25f, 4.25f), new Vector2(-4.25f, 4.25f)),
            (new Vector2(-4.25f, 4.25f), new Vector2(-4.25f, -4.25f)),
            (new Vector2(-1.75f, -1.75f), new Vector2(-1.75f, -1.75f)),
            (new Vector2(0, 0), new Vector2(0, 0)),
            (new Vector2(1.75f, 1.75f), new Vector2(1.75f, 1.75f))),

        // Speaker: a small box, the cone opening to the right, and two round sound waves around it.
        LineIcon.Speaker => lines(stroke, [
            (new Vector2(-4.5f, -1.25f), new Vector2(-2.75f, -1.25f)),
            (new Vector2(-2.75f, -1.25f), new Vector2(-0.25f, -3.5f)),
            (new Vector2(-0.25f, -3.5f), new Vector2(-0.25f, 3.5f)),
            (new Vector2(-0.25f, 3.5f), new Vector2(-2.75f, 1.25f)),
            (new Vector2(-2.75f, 1.25f), new Vector2(-4.5f, 1.25f)),
            (new Vector2(-4.5f, 1.25f), new Vector2(-4.5f, -1.25f)),
            .. arc(new Vector2(-0.25f, 0), 2.5f, 50, 6),
            .. arc(new Vector2(-0.25f, 0), 4.75f, 50, 10),
        ]),

        _ => lines(stroke,
            (new Vector2(-3.5f, -3.5f), new Vector2(3.5f, 3.5f)),
            (new Vector2(-3.5f, 3.5f), new Vector2(3.5f, -3.5f))),
    };

    /// <summary>
    /// An arc opening to the right, from -<paramref name="halfAngle"/> to +<paramref name="halfAngle"/> degrees,
    /// as short straight segments (their round ends make it read as a smooth curve).
    /// </summary>
    private static (Vector2 from, Vector2 to)[] arc(Vector2 centre, float radius, float halfAngle, int segments) {
        var result = new (Vector2, Vector2)[segments];

        Vector2 pointAt(int i) {
            float angle = (-halfAngle + 2 * halfAngle * i / segments) * MathF.PI / 180;
            return centre + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        for (int i = 0; i < segments; i++)
            result[i] = (pointAt(i), pointAt(i + 1));

        return result;
    }

    private static Container lines(float stroke, params (Vector2 from, Vector2 to)[] segments) {
        var container = new Container { Anchor = Anchor.Centre, Origin = Anchor.Centre };

        foreach (var (from, to) in segments)
            container.Add(line(from, to, stroke));

        return container;
    }

    private static Drawable line(Vector2 from, Vector2 to, float stroke) {
        var delta = to - from;

        // A zero-length segment is a dot; a stroke-sized one would look fainter than the lines, so it's a bit bigger.
        if (delta == Vector2.Zero) stroke *= 1.6f;

        return new CircularContainer
        {
            Size = new Vector2(delta.Length + stroke, stroke),
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Position = (from + to) / 2,
            Rotation = MathF.Atan2(delta.Y, delta.X) * 180 / MathF.PI,
            Masking = true,
            Child = new Box { RelativeSizeAxes = Axes.Both },
        };
    }
}
