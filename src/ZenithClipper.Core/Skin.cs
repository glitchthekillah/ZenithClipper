namespace ZenithClipper;

/// <summary>Corner shape a skin draws its panels and buttons with.</summary>
public enum SkinCorners { Round, Chamfer }

/// <summary>A Supporter Pack skin: a full restyle of the panel, overlay and editor (palette, fonts, corner shape,
/// save moment, sounds and animated background), not just a recolour. Colours are plain RGB so WinForms and
/// Avalonia can both use them. Ember (null spec) is the free look and keeps the Appearance accent and tone.</summary>
public sealed record SkinSpec
{
    public required string Name { get; init; }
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
        Name = "Netrunner",
        Bg = (7, 7, 11), Surface = (13, 13, 20), Raised = (20, 20, 30), Hover = (28, 28, 42), Line = (60, 58, 20), Divider = (30, 30, 40), Selected = (40, 38, 14),
        Text = (233, 247, 255), Muted = (143, 166, 179), Faint = (96, 112, 122),
        Accent = (252, 238, 10), AccentEnd = (252, 238, 10), Ink = (7, 7, 11),
        Alt = (0, 240, 255), Alt2 = (255, 0, 60),
        Corners = SkinCorners.Chamfer,
        DisplayFont = "Chakra Petch", TextFont = "Chakra Petch", MonoFont = "Share Tech Mono",
        FontFiles = ["ChakraPetch-Medium.ttf", "ChakraPetch-Bold.ttf", "ShareTechMono-Regular.ttf"],
    };

    /// <summary>Selectable skins, in menu order. The rest of the Supporter Pack is added here as each one is built.</summary>
    public static readonly string[] Names = [Ember, Netrunner.Name];

    public static SkinSpec? Find(string? name) => name switch
    {
        "Netrunner" => Netrunner,
        _ => null,
    };
}
