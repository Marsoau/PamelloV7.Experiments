using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;
using PamelloV7.Experiments.Game.Elements.Player;

namespace PamelloV7.Experiments.Game.Elements;

/// <summary>
/// Figma "Check Box" (without its text): a 12x12 box, radius 4 (scalable as a whole); grey when off, the accent when on,
/// with a light check mark. Checking draws the mark in, from its short end to its long one, like a pen stroke;
/// unchecking takes it back the same way. Only displays <see cref="Checked"/>; whoever owns it decides what toggles it.
/// </summary>
public partial class Checkbox : CompositeDrawable
{
    /// <summary>The design's box size; everything else (corners, mark, stroke) is in proportion to it.</summary>
    private const float design_box_size = 12;

    private const double colour_duration = 150;

    // Quick, and front-loaded: the pen starts fast and eases into the end of the stroke.
    private const double draw_duration = 250;
    private const double erase_duration = 150;

    /// <summary>The design's check mark colour.</summary>
    private static readonly Colour4 mark_colour = Colour4.FromHex("D2D2D2");

    public readonly BindableBool Checked = new BindableBool();

    private readonly Bindable<Colour4> accent = new Bindable<Colour4>();

    private readonly Box box;
    private readonly CheckMark mark;

    /// <param name="boxSize">Size of the box (the design's is 12); the design is scaled up or down to it as a whole.</param>
    public Checkbox(float boxSize = design_box_size) {
        Size = new Vector2(boxSize);

        InternalChild = new Container
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(design_box_size),
            Scale = new Vector2(boxSize / design_box_size),
            Children = [
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 4,
                    Child = box = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PlayerColours.Raised,
                    },
                },
                mark = new CheckMark
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Colour = mark_colour,
                },
            ],
        };
    }

    [BackgroundDependencyLoader]
    private void load(PlayerTheme theme) => accent.BindTo(theme.Accent);

    protected override void LoadComplete() {
        base.LoadComplete();

        Checked.BindValueChanged(c => {
            box.FadeColour(c.NewValue ? accent.Value : PlayerColours.Raised, colour_duration, Easing.OutQuint);
            mark.TransformTo(nameof(CheckMark.Progress), c.NewValue ? 1f : 0f,
                c.NewValue ? draw_duration : erase_duration, Easing.OutQuint);
        }, true);
        accent.BindValueChanged(c => {
            if (Checked.Value) box.FadeColour(c.NewValue, PlayerTheme.TRANSITION_DURATION);
        });

        FinishTransforms(true);
    }

    /// <summary>
    /// The design's check mark vector (8x8, in the box's middle), redrawn as the round-ended stroke it outlines so it can
    /// be drawn in: <see cref="Progress"/> 0 shows nothing, 1 the whole mark, in between the part a pen would have drawn.
    /// </summary>
    private partial class CheckMark : CompositeDrawable
    {
        private const float stroke = 1.76f;

        // The stroke's middle line (from the design's outline), relative to the mark's centre.
        private static readonly Vector2 start = new(-3.12f, 0.62f);
        private static readonly Vector2 corner = new(-0.97f, 2.77f);
        private static readonly Vector2 end = new(3.12f, -1.73f);

        private static readonly float first_length = (corner - start).Length;
        private static readonly float total_length = first_length + (end - corner).Length;

        private readonly Drawable firstStroke;
        private readonly Drawable secondStroke;

        private float progress;

        public float Progress {
            get => progress;
            set {
                progress = value;
                updateStrokes();
            }
        }

        public CheckMark() {
            Size = new Vector2(8);

            InternalChildren = [
                firstStroke = line(),
                secondStroke = line(),
            ];

            updateStrokes();
        }

        private void updateStrokes() {
            float drawn = Math.Clamp(progress, 0, 1) * total_length;

            place(firstStroke, start, corner, Math.Min(drawn, first_length) / first_length);
            place(secondStroke, corner, end, Math.Max(drawn - first_length, 0) / (total_length - first_length));
        }

        /// <summary>Shows the first <paramref name="fraction"/> of the stroke from <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static void place(Drawable line, Vector2 from, Vector2 to, float fraction) {
            line.Alpha = fraction > 0 ? 1 : 0;

            var delta = (to - from) * fraction;
            line.Width = delta.Length + stroke;
            line.Position = from + delta / 2;
            line.Rotation = MathF.Atan2(to.Y - from.Y, to.X - from.X) * 180 / MathF.PI;
        }

        private static Drawable line() => new CircularContainer
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Height = stroke,
            Masking = true,
            Child = new Box { RelativeSizeAxes = Axes.Both },
        };
    }
}
