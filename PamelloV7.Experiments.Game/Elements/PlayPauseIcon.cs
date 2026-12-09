using System;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;

namespace PamelloV7.Experiments.Game.Elements;

/// <summary>
/// Play / pause icon in the <see cref="LineIcons"/> style (round-ended strokes) that morphs between the two.
/// Both shapes are drawn from the same three strokes: the pause's left bar is the triangle's left edge, and its right
/// bar is two halves meeting in the middle, which swing out into the triangle's two slanted edges.
/// <see cref="Progress"/> (0 = pause, 1 = play) places the strokes; changing <see cref="ShowPlay"/> eases it with a
/// framework transform.
/// </summary>
public partial class PlayPauseIcon : CompositeDrawable
{
    private const double morph_duration = 500;

    private const float half_height = 3.25f;

    // Pause: two bars. Play: a right-pointing triangle, a bit right of centre so it looks centred.
    private const float bar_x = 2;
    private const float triangle_left = -2.25f;
    private const float triangle_tip = 3.25f;

    /// <summary>Show the play triangle (true) or the pause bars (false).</summary>
    public readonly BindableBool ShowPlay = new BindableBool();

    private readonly float stroke;
    private readonly Drawable[] strokes;

    private float progress;

    /// <summary>0 = pause bars, 1 = play triangle; in between, the strokes are interpolated.</summary>
    public float Progress {
        get => progress;
        set {
            progress = value;
            updateStrokes();
        }
    }

    public PlayPauseIcon(float stroke = LineIcons.BOLD_STROKE) {
        this.stroke = stroke;
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;

        strokes = new Drawable[3];
        for (int i = 0; i < strokes.Length; i++) {
            AddInternal(strokes[i] = new CircularContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Masking = true,
                Child = new Box { RelativeSizeAxes = Axes.Both },
            });
        }

        updateStrokes();
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        ShowPlay.BindValueChanged(play => this.TransformTo(nameof(Progress), play.NewValue ? 1f : 0f, morph_duration, Easing.OutQuint), true);
        // The initial state appears as it is, without morphing into it.
        FinishTransforms();
    }

    private void updateStrokes() {
        // Left edge: pause's left bar -> triangle's left side.
        place(strokes[0],
            lerp(new Vector2(-bar_x, -half_height), new Vector2(triangle_left, -half_height)),
            lerp(new Vector2(-bar_x, half_height), new Vector2(triangle_left, half_height)));

        // Upper half of the right bar -> triangle's top edge.
        place(strokes[1],
            lerp(new Vector2(bar_x, -half_height), new Vector2(triangle_left, -half_height)),
            lerp(new Vector2(bar_x, 0), new Vector2(triangle_tip, 0)));

        // Lower half of the right bar -> triangle's bottom edge.
        place(strokes[2],
            lerp(new Vector2(bar_x, half_height), new Vector2(triangle_left, half_height)),
            lerp(new Vector2(bar_x, 0), new Vector2(triangle_tip, 0)));
    }

    private Vector2 lerp(Vector2 pause, Vector2 play) => pause + (play - pause) * progress;

    private void place(Drawable line, Vector2 from, Vector2 to) {
        var delta = to - from;

        line.Size = new Vector2(delta.Length + stroke, stroke);
        line.Position = (from + to) / 2;
        line.Rotation = MathF.Atan2(delta.Y, delta.X) * 180 / MathF.PI;
    }
}
