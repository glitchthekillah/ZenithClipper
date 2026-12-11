namespace ZenithClipper;

/// <summary>Corner shape a skin draws its panels and buttons with.</summary>
public enum SkinCorners { Round, Chamfer, Square, Slant }

/// <summary>Which skin's effects (save moment, sounds, backdrop, headline treatment) to use.</summary>
public enum SkinStyle { Netrunner, Acid, Fighter, Rebel, Adaptive }

/// <summary>A Supporter Pack skin: a full restyle of the panel, overlay and editor (palette, fonts, corner shape,
/// save moment, sounds and animated background), not just a recolour. Colours are plain RGB so WinForms and
/// Avalonia can both use them. Ember (null spec) is the regular look and keeps the Appearance accent and tone.</summary>
public sealed record SkinSpec
{
    public required string Name { get; init; }
    public required SkinStyle Style { get; init; }
    public required (byte R, byte G, byte B) Bg { get; init; }
    public required (byte R, byte G, byte B) Surface { get; init; }
    public required (byte R, byte G, byte B) Raised { get; init; }
    public required (byte R, byte G, byte B) Hover { get; init; }
    public required (byte R, byte G, byte B) Line { get; init; }
    public required (byte R, byte G, byte B) Divider { get; init; }
    public required (byte R, byte G, byte B) Selected { get; init; }
    public required (byte R, byte G, byte B) Text { get; init; }
    public required (byte R, byte G, byte B) Muted { get; init; }
    public required (byte R, byte G, byte B) Faint { get; init; }
    public required (byte R, byte G, byte B) Accent { get; init; }
    public required (byte R, byte G, byte B) AccentEnd { get; init; }
    public required (byte R, byte G, byte B) Ink { get; init; }
    /// <summary>Second and third signature colours (glitch channels, highlights).</summary>
    public required (byte R, byte G, byte B) Alt { get; init; }
    public required (byte R, byte G, byte B) Alt2 { get; init; }
    public SkinCorners Corners { get; init; } = SkinCorners.Round;
    /// <summary>Font family names and the bundled .ttf files (under fonts/ next to the app) that provide them.</summary>
    public string? DisplayFont { get; init; }
    public string? TextFont { get; init; }
    public string? MonoFont { get; init; }
    public string[] FontFiles { get; init; } = [];
}

public static class Skins
{
    public const string Ember = "Ember";

    public static readonly SkinSpec Netrunner = new()
    {
        Name = "Netrunner", Style = SkinStyle.Netrunner,
        Bg = (7, 7, 11), Surface = (13, 13, 20), Raised = (20, 20, 30), Hover = (28, 28, 42), Line = (60, 58, 20), Divider = (30, 30, 40), Selected = (40, 38, 14),
        Text = (233, 247, 255), Muted = (143, 166, 179), Faint = (96, 112, 122),
        Accent = (252, 238, 10), AccentEnd = (252, 238, 10), Ink = (7, 7, 11), Alt = (0, 240, 255), Alt2 = (255, 0, 60),
        Corners = SkinCorners.Chamfer,
        DisplayFont = "Chakra Petch", TextFont = "Chakra Petch", MonoFont = "Share Tech Mono",
        FontFiles = ["ChakraPetch-Medium.ttf", "ChakraPetch-Bold.ttf", "ShareTechMono-Regular.ttf"],
    };

    public static readonly SkinSpec Acid = new()
    {
        Name = "Acid", Style = SkinStyle.Acid,
        Bg = (10, 10, 10), Surface = (18, 18, 18), Raised = (26, 26, 26), Hover = (36, 36, 36), Line = (58, 58, 58), Divider = (34, 34, 34), Selected = (44, 56, 0),
        Text = (242, 242, 242), Muted = (170, 170, 170), Faint = (115, 115, 115),
        Accent = (198, 255, 0), AccentEnd = (198, 255, 0), Ink = (10, 10, 10), Alt = (255, 43, 214), Alt2 = (198, 255, 0),
        Corners = SkinCorners.Square,
        DisplayFont = "Archivo Black", TextFont = "IBM Plex Mono", MonoFont = "IBM Plex Mono",
        FontFiles = ["ArchivoBlack-Regular.ttf", "IBMPlexMono-Medium.ttf"],
    };

    public static readonly SkinSpec Fighter = new()
    {
        Name = "Fighter", Style = SkinStyle.Fighter,
        Bg = (14, 6, 6), Surface = (24, 10, 10), Raised = (36, 14, 14), Hover = (50, 20, 20), Line = (110, 30, 30), Divider = (44, 18, 18), Selected = (90, 20, 26),
        Text = (255, 255, 255), Muted = (214, 190, 190), Faint = (150, 120, 120),
        Accent = (255, 207, 46), AccentEnd = (255, 176, 0), Ink = (20, 8, 0), Alt = (200, 16, 46), Alt2 = (31, 79, 214),
        Corners = SkinCorners.Slant,
        DisplayFont = "Anton", TextFont = "Russo One", MonoFont = "Russo One",
        FontFiles = ["Anton-Regular.ttf", "RussoOne-Regular.ttf"],
    };

    public static readonly SkinSpec Rebel = new()
    {
        Name = "Rebel Menu", Style = SkinStyle.Rebel,
        Bg = (12, 2, 3), Surface = (22, 4, 6), Raised = (34, 6, 9), Hover = (52, 10, 14), Line = (120, 10, 20), Divider = (40, 8, 10), Selected = (120, 0, 12),
        Text = (255, 255, 255), Muted = (220, 180, 182), Faint = (150, 110, 112),
        Accent = (230, 0, 18), AccentEnd = (255, 40, 50), Ink = (255, 255, 255), Alt = (255, 255, 255), Alt2 = (0, 0, 0),
        Corners = SkinCorners.Slant,
        DisplayFont = "Bebas Neue", TextFont = "Barlow Condensed SemiBold", MonoFont = "Barlow Condensed SemiBold",
        FontFiles = ["BebasNeue-Regular.ttf", "BarlowCondensed-SemiBold.ttf"],
    };

    /// <summary>Adaptive's colours are replaced at runtime with ones read from the game you're playing.</summary>
    public static readonly SkinSpec Adaptive = new()
    {
        Name = "Adaptive", Style = SkinStyle.Adaptive,
        Bg = (8, 8, 12), Surface = (16, 16, 22), Raised = (24, 24, 32), Hover = (34, 34, 44), Line = (48, 48, 60), Divider = (30, 30, 38), Selected = (40, 40, 52),
        Text = (243, 241, 234), Muted = (185, 182, 196), Faint = (120, 118, 130),
        Accent = (255, 107, 74), AccentEnd = (255, 107, 74), Ink = (12, 8, 6), Alt = (255, 107, 74), Alt2 = (255, 107, 74),
        Corners = SkinCorners.Round,
        DisplayFont = "Barlow", TextFont = "Barlow", MonoFont = "IBM Plex Mono",
        FontFiles = ["Barlow-Medium.ttf", "Barlow-Bold.ttf", "IBMPlexMono-Medium.ttf"],
    };

    static readonly SkinSpec[] all = [Netrunner, Acid, Fighter, Rebel, Adaptive];

    /// <summary>Selectable skins, in menu order.</summary>
    public static readonly string[] Names = [Ember, .. all.Select(s => s.Name)];

    public static SkinSpec? Find(string? name) => all.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>A skin with your chosen accent in place of its own: buttons, highlights, selection and lines follow it,
    /// while the skin's fonts, shapes, effects and backgrounds stay.</summary>
    public static SkinSpec Recolour(SkinSpec skin, (byte R, byte G, byte B) accent)
    {
        (byte, byte, byte) white = (255, 255, 255), black = (0, 0, 0);
        double lum = (0.2126 * accent.R + 0.7152 * accent.G + 0.0722 * accent.B) / 255;
        return skin with
        {
            Accent = accent, AccentEnd = Appearance.Mix(accent, white, .15),
            Ink = lum > .55 ? Appearance.Mix(skin.Bg, black, .3) : ((byte)255, (byte)255, (byte)255),
            Selected = Appearance.Mix(accent, skin.Bg, .78), Line = Appearance.Mix(accent, skin.Bg, .72),
            // Acid's highlight follows the accent; other skins keep their contrasting signature colours.
            Alt2 = skin.Style is SkinStyle.Acid ? accent : skin.Alt2,
        };
    }

    /// <summary>Adaptive with its accent family taken from a game colour (most saturated colour of its icon or window).</summary>
    public static SkinSpec AdaptTo((byte R, byte G, byte B) game)
    {
        (byte, byte, byte) white = (255, 255, 255), black = (0, 0, 0);
        var bg = Appearance.Mix(game, black, .93);
        double lum = (0.2126 * game.R + 0.7152 * game.G + 0.0722 * game.B) / 255;
        return Adaptive with
        {
            Bg = bg, Surface = Appearance.Mix(game, black, .88), Raised = Appearance.Mix(game, black, .82), Hover = Appearance.Mix(game, black, .74),
            Line = Appearance.Mix(game, black, .6), Divider = Appearance.Mix(game, black, .8), Selected = Appearance.Mix(game, black, .65),
            Accent = game, AccentEnd = Appearance.Mix(game, white, .25), Alt = Appearance.Mix(game, white, .35), Alt2 = game,
            Ink = lum > .55 ? ((byte)12, (byte)8, (byte)6) : ((byte)255, (byte)255, (byte)255),
        };
    }
}
