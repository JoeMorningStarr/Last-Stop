using UnityEngine;

// One place for the look of the whole interface: modern, simple, and warm like the lantern-lit market.
// Flat dark panels, thin amber accent lines, teal for the player, coral for danger, gold for rewards.
// Colors follow the Visual Style Guide (navy #14171F, panel #1E2A33, amber #F5B65E, gold #FFD18C,
// teal #4FC3B0, coral #E86A5C, text #F2EFE8).
public static class UITheme
{
    static Color Hex(string h, float a = 1f) { Color c; ColorUtility.TryParseHtmlString(h, out c); c.a = a; return c; }

    public static readonly Color Navy      = Hex("#14171F");
    public static readonly Color Panel     = Hex("#161B24", 0.86f);   // flat, slightly see-through
    public static readonly Color PanelSolid= Hex("#1E2A33", 0.97f);
    public static readonly Color Surface   = Hex("#26323D");          // buttons and slots
    public static readonly Color Line      = Hex("#F2EFE8", 0.14f);   // hairlines
    public static readonly Color Text      = Hex("#F2EFE8");
    public static readonly Color TextDim   = Hex("#A9AFB8");
    public static readonly Color Amber     = Hex("#F5B65E");          // accent, primary buttons, selection
    public static readonly Color Gold      = Hex("#FFD18C");          // titles, score, rewards
    public static readonly Color Teal      = Hex("#4FC3B0");          // player health
    public static readonly Color Coral     = Hex("#E86A5C");          // danger, bosses, low health
    public static readonly Color Energy    = Hex("#5AA9F0");          // special bar
    public static readonly Color Headband  = Hex("#C0392B");
    public static readonly Color Shade     = Hex("#0B0D12", 0.78f);   // full-screen dim behind menus
    public static readonly Color BarBack   = Hex("#000000", 0.55f);

    static Font display, body;
    // Headings: Barlow Condensed Bold. Body: Barlow SemiBold. Arabic keeps the game font (it has the Arabic glyphs).
    public static Font Display(Font fallback) { if (Loc.Arabic) return fallback; if (display == null) display = Resources.Load<Font>("Fonts/BarlowCondensed-Bold"); return display != null ? display : fallback; }
    public static Font Body(Font fallback) { if (Loc.Arabic) return fallback; if (body == null) body = Resources.Load<Font>("Fonts/Barlow-SemiBold"); return body != null ? body : fallback; }

    // Text this size or larger uses the display font.
    public const int DisplaySize = 34;
}
