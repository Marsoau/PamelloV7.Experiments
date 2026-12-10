using osu.Framework.Graphics;

namespace PamelloV7.Experiments.Game.Elements.Player;

/// <summary>
/// Player palette, by role. Based on the PamelloClientV1 Figma file (originals in comments), with the darks spread
/// further apart so neighbouring surfaces are distinguishable (~5-7 points of perceived lightness per step instead of ~2),
/// and the faint text and accent lifted to readable contrast. Hue and structure are unchanged.
/// </summary>
public static class PlayerColours
{
    // Surfaces, darkest to lightest.

    /// <summary>Window background. (Figma: 0C0C0C)</summary>
    public static readonly Colour4 Background = Colour4.FromHex("0C0C0C");

    /// <summary>Inset areas: the info panel and active buttons. (Figma Black 2: 121212)</summary>
    public static readonly Colour4 Inset = Colour4.FromHex("141414");

    /// <summary>Active buttons while hovered: a step lighter than the card, so it reads as lit up.</summary>
    public static readonly Colour4 InsetHover = Colour4.FromHex("262626");

    /// <summary>The player card itself. (Figma Black 3: 171717)</summary>
    public static readonly Colour4 Card = Colour4.FromHex("1F1F1F");

    /// <summary>Raised elements: inactive buttons, empty cover. (Figma Black 4: 1C1C1C)</summary>
    public static readonly Colour4 Raised = Colour4.FromHex("2C2C2C");

    /// <summary>Unfilled part of the time slider. (Figma Black 6: 262626)</summary>
    public static readonly Colour4 Track = Colour4.FromHex("3A3A3A");

    // Text and highlights.

    /// <summary>Main text: song name, times, active button labels. (Figma: FFFFFF)</summary>
    public static readonly Colour4 TextPrimary = Colour4.White;

    /// <summary>"Added by" etc. (Figma: 8C8C8C)</summary>
    public static readonly Colour4 TextSecondary = Colour4.FromHex("9A9A9A");

    /// <summary>Hovered / pressed grey text (menu tabs, queue entries): halfway between grey and white, so it doesn't glare.</summary>
    public static readonly Colour4 TextHover = Colour4.FromHex("CDCDCD");

    /// <summary>Song id / modes row. (Figma: white 20%)</summary>
    public static readonly Colour4 TextFaint = Colour4.White.Opacity(0.38f);

    /// <summary>Labels of inactive buttons. (Figma: 565656)</summary>
    public static readonly Colour4 TextInactive = Colour4.FromHex("707070");

    /// <summary>
    /// Starting accent (user names, slider knob). (Figma: A13436)
    /// The accent is live-changeable: use <see cref="PlayerTheme.Accent"/>, not this.
    /// </summary>
    public static readonly Colour4 DefaultAccent = Colour4.FromHex("C2474A");

    /// <summary>Fixed "warning / destructive" red (e.g. the close button). Unlike the accent, never changes.</summary>
    public static readonly Colour4 Danger = Colour4.FromHex("C2474A");

    /// <summary>Fixed "on" green for toggles that switch something live (e.g. the speaker). Never changes.</summary>
    public static readonly Colour4 Positive = Colour4.FromHex("4CAF6A");

    /// <summary><see cref="Positive"/> while hovered: a step lighter.</summary>
    public static readonly Colour4 PositiveHover = Colour4.FromHex("6CC487");

    /// <summary>Played part of the time slider. (Figma: DEDEDE)</summary>
    public static readonly Colour4 Progress = Colour4.FromHex("DEDEDE");
}
