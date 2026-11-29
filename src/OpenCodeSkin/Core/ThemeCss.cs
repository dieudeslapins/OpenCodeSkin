using System.Globalization;
using System.Text;

namespace OpenCodeSkin.Core;

/// <summary>Fully resolved colors used by both the CSS writer and the live preview.</summary>
public sealed class ResolvedPalette
{
    public bool IsDark;
    public Rgb Deep, Base, L1, L2, L3, L4;
    public Rgb Text, TextStrong, Muted, Faint, IconBase;
    public Rgb Accent, AccentSoft, OnAccent;
    public Rgb Border, BorderStrong, BorderWeak;
    public Rgb Green, Yellow, Red, Orange, Purple, Cyan, Pink;
    public Rgb SyntaxComment, SyntaxKeyword, SyntaxString, SyntaxPrimitive, SyntaxConstant,
        SyntaxType, SyntaxProperty, SyntaxNumber, SyntaxOperator, SyntaxVariable, SyntaxPunctuation;
    public double Radius;
    public double FontSize;
    public string Sans = "Segoe UI";
    public string Mono = "Cascadia Code";

    public Rgb BgForWindow => Deep;
}

/// <summary>Paramètres du fond d'écran effectivement injecté.</summary>
public sealed record WallpaperRender(
    string DataUri,
    string? PreviousDataUri,
    double Dim,
    double Blur,
    double PanelOpacity,
    string Transition = WallpaperTransitions.Fade,
    int TransitionMs = 900,
    bool KenBurns = false);

public static class ThemeCss
{
    // ---------- helpers ----------

    private static Rgb Hsl(Rgb c, double dh = 0, double ds = 0, double dl = 0)
    {
        var (h, s, l) = c.ToHsl();
        return Rgb.FromHsl(h + dh, s + ds, l + dl);
    }

    /// <summary>Radix-like 12 steps: 100 = lightest, 1200 = darkest.</summary>
    public static Rgb[] Scale(Rgb seed)
    {
        var s = seed;
        return new[]
        {
            Rgb.Mix(Rgb.White, s, 0.05),
            Rgb.Mix(Rgb.White, s, 0.12),
            Rgb.Mix(Rgb.White, s, 0.30),
            Rgb.Mix(Rgb.White, s, 0.50),
            Rgb.Mix(Rgb.White, s, 0.72),
            s,
            s.Shade(0.07),
            s.Shade(0.15),
            s.Shade(0.23),
            s.Shade(0.31),
            s.Shade(0.40),
            s.Shade(0.56),
        };
    }

    private static (Rgb Color, double Alpha)? ParseWithAlpha(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var s = value.Trim().TrimStart('#');
        if (s.Length == 8)
        {
            var c = Rgb.Parse("#" + s[..6], Rgb.White);
            var a = Convert.ToInt32(s[6..], 16) / 255.0;
            return (c, a);
        }
        if (s.Length is 3 or 6)
        {
            var c = Rgb.Parse("#" + s, Rgb.White);
            if (s.Length == 6 && value.Trim().StartsWith('#')) return (c, 1.0);
            return (c, 1.0);
        }
        return null;
    }

    private static Rgb MixAlphaOver(this Rgb background, Rgb color, double alpha)
        => Rgb.Mix(background, color, Clamp01(alpha));

    private static double Clamp01(double v) => Math.Clamp(v, 0, 1);

    public static ResolvedPalette Resolve(SkinConfig cfg)
    {
        var bg = cfg.BgColor;
        var text = cfg.TextColor;
        var accent = cfg.AccentColor;
        var dark = bg.Luminance < 0.35;

        var p = new ResolvedPalette { IsDark = dark, Deep = bg };

        // Background layers: anchored on the user's background, using panel for layer-01.
        if (dark)
        {
            var (h, s, l) = bg.ToHsl();
            p.Deep = bg;
            p.Base = Rgb.FromHsl(h, s * 0.92, Math.Min(0.98, l + 0.028));
            p.L1 = cfg.PanelColor;
            p.L2 = Rgb.FromHsl(h, s * 0.88, Math.Min(0.98, l + 0.085));
            p.L3 = Rgb.FromHsl(h, s * 0.84, Math.Min(0.98, l + 0.115));
            p.L4 = Rgb.FromHsl(h, s * 0.78, Math.Min(0.98, l + 0.180));
        }
        else
        {
            var (h, s, l) = bg.ToHsl();
            p.Deep = bg;
            p.Base = cfg.PanelColor;
            p.L1 = Rgb.FromHsl(h, s * 0.9, Math.Max(0.02, l - 0.012));
            p.L2 = Rgb.FromHsl(h, s * 0.85, Math.Max(0.02, l - 0.035));
            p.L3 = Rgb.FromHsl(h, s * 0.8, Math.Max(0.02, l - 0.06));
            p.L4 = Rgb.FromHsl(h, s * 0.7, Math.Max(0.02, l - 0.10));
        }

        p.Text = text;
        p.TextStrong = dark ? Hsl(text, 0, -0.1, 0.16) : Hsl(text, 0, 0, -0.18);
        p.Muted = Rgb.Mix(bg, text, 0.62);
        p.Faint = Rgb.Mix(bg, text, 0.44);
        p.IconBase = Rgb.Mix(bg, text, 0.80);

        p.Accent = accent;
        p.AccentSoft = Rgb.Mix(p.Base, accent, dark ? 0.16 : 0.12);
        p.OnAccent = accent.Contrast(Rgb.White) >= 2.6 ? Rgb.White : new Rgb(12, 12, 16);

        // Borders: user override if provided, otherwise translucent ink.
        var custom = ParseWithAlpha(cfg.Border);
        if (custom is { } b)
        {
            p.Border = p.Base.MixAlphaOver(b.Color, b.Alpha);
            p.BorderWeak = Rgb.Mix(p.Base, p.Border, 0.55);
            p.BorderStrong = Rgb.Mix(p.Border, text, 0.18);
        }
        else
        {
            var ink = dark ? Rgb.White : Rgb.Black;
            p.Border = Rgb.Mix(bg, ink, 0.16);
            p.BorderWeak = Rgb.Mix(bg, ink, 0.09);
            p.BorderStrong = Rgb.Mix(bg, ink, 0.26);
        }

        // Semantic families.
        p.Green = dark ? new Rgb(63, 185, 80) : new Rgb(26, 127, 55);
        p.Yellow = dark ? new Rgb(210, 153, 34) : new Rgb(154, 103, 0);
        p.Red = dark ? new Rgb(248, 81, 73) : new Rgb(207, 34, 46);
        p.Cyan = dark ? new Rgb(86, 182, 194) : new Rgb(9, 105, 218);
        p.Orange = dark ? new Rgb(255, 140, 0) : new Rgb(188, 76, 0);
        p.Purple = dark ? new Rgb(188, 140, 255) : new Rgb(130, 80, 223);
        p.Pink = dark ? new Rgb(247, 120, 186) : new Rgb(191, 90, 242);

        ResolveSyntax(cfg, p);
        p.Radius = cfg.Radius;
        p.FontSize = cfg.FontSize;
        p.Sans = cfg.Sans;
        p.Mono = cfg.Mono;
        return p;
    }

    private static Rgb Synth(Rgb accent, double rotate, double sat, double light)
    {
        var (h, s, _) = accent.ToHsl();
        return Rgb.FromHsl(h + rotate, sat, light);
    }

    private static void ResolveSyntax(SkinConfig cfg, ResolvedPalette p)
    {
        var dark = p.IsDark;
        var accent = p.Accent;
        var (_, accS, _) = accent.ToHsl();
        var lStrong = dark ? 0.72 : 0.34;

        switch (cfg.Syntax)
        {
            case "github":
                p.SyntaxComment = dark ? new Rgb(139, 148, 158) : new Rgb(106, 115, 125);
                p.SyntaxKeyword = dark ? new Rgb(255, 123, 114) : new Rgb(207, 34, 46);
                p.SyntaxString = dark ? new Rgb(165, 214, 255) : new Rgb(10, 48, 105);
                p.SyntaxPrimitive = dark ? new Rgb(255, 166, 87) : new Rgb(149, 56, 0);
                p.SyntaxConstant = dark ? new Rgb(121, 192, 255) : new Rgb(5, 80, 174);
                p.SyntaxType = dark ? new Rgb(126, 231, 135) : new Rgb(17, 99, 41);
                p.SyntaxProperty = dark ? new Rgb(210, 168, 255) : new Rgb(130, 80, 223);
                p.SyntaxNumber = p.SyntaxConstant;
                p.SyntaxOperator = p.Text;
                p.SyntaxVariable = p.Text;
                break;
            case "nord":
                p.SyntaxComment = dark ? new Rgb(97, 110, 136) : new Rgb(120, 130, 150);
                p.SyntaxKeyword = dark ? new Rgb(129, 161, 193) : new Rgb(94, 129, 172);
                p.SyntaxString = dark ? new Rgb(163, 190, 140) : new Rgb(111, 135, 88);
                p.SyntaxPrimitive = dark ? new Rgb(136, 192, 208) : new Rgb(94, 129, 172);
                p.SyntaxConstant = dark ? new Rgb(180, 142, 173) : new Rgb(141, 104, 134);
                p.SyntaxType = dark ? new Rgb(143, 188, 187) : new Rgb(94, 129, 172);
                p.SyntaxProperty = p.SyntaxPrimitive;
                p.SyntaxNumber = p.SyntaxConstant;
                p.SyntaxOperator = p.Text;
                p.SyntaxVariable = p.Text;
                break;
            case "dracula":
                p.SyntaxComment = dark ? new Rgb(98, 114, 164) : new Rgb(130, 140, 170);
                p.SyntaxKeyword = dark ? new Rgb(255, 121, 198) : new Rgb(160, 30, 110);
                p.SyntaxString = dark ? new Rgb(241, 250, 140) : new Rgb(100, 120, 0);
                p.SyntaxPrimitive = dark ? new Rgb(255, 184, 108) : new Rgb(160, 80, 0);
                p.SyntaxConstant = dark ? new Rgb(189, 147, 249) : new Rgb(120, 70, 200);
                p.SyntaxType = dark ? new Rgb(139, 233, 253) : new Rgb(20, 120, 140);
                p.SyntaxProperty = p.SyntaxConstant;
                p.SyntaxNumber = p.SyntaxPrimitive;
                p.SyntaxOperator = p.SyntaxKeyword;
                p.SyntaxVariable = p.Text;
                break;
            case "tokyo":
                p.SyntaxComment = dark ? new Rgb(86, 95, 137) : new Rgb(130, 140, 170);
                p.SyntaxKeyword = dark ? new Rgb(187, 154, 247) : new Rgb(120, 70, 200);
                p.SyntaxString = dark ? new Rgb(158, 206, 106) : new Rgb(80, 120, 0);
                p.SyntaxPrimitive = dark ? new Rgb(255, 158, 100) : new Rgb(180, 80, 0);
                p.SyntaxConstant = dark ? new Rgb(125, 207, 255) : new Rgb(0, 100, 160);
                p.SyntaxType = dark ? new Rgb(42, 195, 222) : new Rgb(0, 110, 130);
                p.SyntaxProperty = p.SyntaxConstant;
                p.SyntaxNumber = p.SyntaxPrimitive;
                p.SyntaxOperator = p.SyntaxKeyword;
                p.SyntaxVariable = p.Text;
                break;
            default: // "auto" — derive from the chosen accent
                p.SyntaxComment = Rgb.Mix(p.Base, p.Text, 0.45);
                p.SyntaxKeyword = accent;
                p.SyntaxString = Synth(accent, 128, Math.Max(0.35, accS * 0.9), lStrong);
                p.SyntaxPrimitive = Synth(accent, -128, Math.Max(0.45, accS), lStrong);
                p.SyntaxConstant = Synth(accent, 42, Math.Max(0.35, accS), lStrong + 0.04);
                p.SyntaxType = Synth(accent, 74, Math.Max(0.3, accS * 0.8), lStrong);
                p.SyntaxProperty = Synth(accent, -48, Math.Max(0.4, accS), lStrong + 0.02);
                p.SyntaxNumber = p.SyntaxPrimitive;
                p.SyntaxOperator = Rgb.Mix(p.Text, accent, 0.35);
                p.SyntaxVariable = p.Text;
                break;
        }
    }

    // ---------- CSS ----------

    public static string BuildCss(SkinConfig cfg, WallpaperRender? wallpaper = null, bool wallpaperActive = false)
    {
        var p = Resolve(cfg);
        var dark = p.IsDark;
        var hasWallpaper = wallpaperActive ||
                           (wallpaper is not null && !string.IsNullOrWhiteSpace(wallpaper.DataUri));
        var sb = new StringBuilder(16 * 1024);

        void Var(string name, Rgb c) => sb.Append("  --").Append(name).Append(": ").Append(c.Hex).Append(" !important;\n");
        void VarA(string name, Rgb c, double alpha) => sb.Append("  --").Append(name).Append(": ").Append(c.HexAlpha(alpha)).Append(" !important;\n");
        void VarS(string name, string value) => sb.Append("  --").Append(name).Append(": ").Append(value).Append(" !important;\n");

        var accentScale = Scale(p.Accent);
        var greenScale = Scale(p.Green);
        var yellowScale = Scale(p.Yellow);
        var redScale = Scale(p.Red);
        var cyanScale = Scale(p.Cyan);
        var orangeScale = Scale(p.Orange);
        var purpleScale = Scale(p.Purple);
        var pinkScale = Scale(p.Pink);

        sb.Append("/* OpenCode Skin Injector — thème généré */\n:root {\n");
        sb.Append("  color-scheme: ").Append(dark ? "dark" : "light").Append(" !important;\n");
        sb.Append("  --text-mix-blend-mode: ").Append(dark ? "plus-lighter" : "multiply").Append(" !important;\n");

        // neutral v2 ramp (50 -> 1200)
        var neutral = new[]
        {
            dark ? Rgb.Mix(p.Text, Rgb.White, 0.55) : p.Base.Tint(0.55),
            dark ? Rgb.Mix(p.Text, Rgb.White, 0.35) : p.Base.Tint(0.30),
            dark ? Rgb.Mix(p.Text, Rgb.White, 0.18) : p.Base.Tint(0.10),
            Rgb.Mix(p.Deep, p.Text, 0.80),
            Rgb.Mix(p.Deep, p.Text, 0.62),
            p.Muted,
            p.Faint,
            p.L4,
            p.L3,
            p.L2,
            p.L1,
            p.Base,
            dark ? p.Deep.Shade(0.35) : p.Deep,
        };
        var steps = new[] { "50", "100", "200", "300", "400", "500", "600", "700", "800", "900", "1000", "1100", "1200" };
        for (var i = 0; i < steps.Length; i++) Var("v2-grey-" + steps[i], neutral[i]);

        AppendScale(sb, "v2-blue", accentScale);
        AppendScale(sb, "v2-green", greenScale);
        AppendScale(sb, "v2-yellow", yellowScale);
        AppendScale(sb, "v2-red", redScale);
        AppendScale(sb, "v2-cyan", cyanScale);
        AppendScale(sb, "v2-orange", orangeScale);
        AppendScale(sb, "v2-purple", purpleScale);
        AppendScale(sb, "v2-pink", pinkScale);

        // ---------- v2 semantic tokens ----------
        if (dark)
        {
            Var("v2-background-bg-deep", p.Deep);
            Var("v2-background-bg-base", p.Base);
            Var("v2-background-bg-layer-01", p.L1);
            Var("v2-background-bg-layer-02", p.L2);
            Var("v2-background-bg-layer-03", p.L3);
            Var("v2-background-bg-layer-04", p.L4);
            Var("v2-background-bg-inverse", p.Text);
            Var("v2-background-bg-contrast", p.L4);
            Var("v2-background-bg-accent", p.Accent);
            Var("v2-background-bg-button-neutral", Rgb.Mix(p.Base, Rgb.White, 0.06));

            Var("v2-text-text-base", p.Text);
            Var("v2-text-text-muted", p.Muted);
            Var("v2-text-text-faint", p.Faint);
            Var("v2-text-text-inverse", p.Deep);
            Var("v2-text-text-contrast", Rgb.Mix(p.Text, Rgb.White, 0.5));
            Var("v2-text-text-accent", accentScale[3]);
            Var("v2-text-text-accent-hover", accentScale[2]);
            Var("v2-text-text-code-accent", accentScale[3]);
            Var("v2-text-text-code-path", accentScale[2]);

            Var("v2-icon-icon-base", p.IconBase);
            Var("v2-icon-icon-muted", p.Muted);
            Var("v2-icon-icon-faint", p.Faint);
            Var("v2-icon-icon-inverse", p.Deep);
            Var("v2-icon-icon-contrast", p.Text);
            Var("v2-icon-icon-accent", accentScale[3]);
            Var("v2-icon-icon-accent-hover", accentScale[2]);

            Var("v2-border-border-base", p.Border);
            Var("v2-border-border-muted", p.BorderWeak);
            Var("v2-border-border-strong", p.BorderStrong);
            Var("v2-border-border-inverse", p.Text);
            Var("v2-border-border-focus", accentScale[3]);

            VarA("v2-overlay-simple-overlay-hover", Rgb.White, 0.05);
            VarA("v2-overlay-simple-overlay-pressed", Rgb.White, 0.09);
            VarA("v2-overlay-simple-overlay-contrast-hover", Rgb.Black, 0.24);
            VarA("v2-overlay-simple-overlay-contrast-pressed", Rgb.Black, 0.40);
            VarA("v2-overlay-simple-overlay-scrim", Rgb.Black, 0.60);
            Var("v2-overlay-simple-tab-active-scrim", p.L1);
            Var("v2-overlay-simple-tab-hover-scrim", p.L2);
            Var("v2-overlay-simple-tab-scrim", p.Deep);

            Var("v2-state-bg-success", greenScale[11]);
            Var("v2-state-fg-success", greenScale[4]);
            Var("v2-state-border-success", greenScale[8]);
            Var("v2-state-bg-warning", yellowScale[11]);
            Var("v2-state-fg-warning", yellowScale[4]);
            Var("v2-state-border-warning", yellowScale[8]);
            Var("v2-state-bg-danger", redScale[11]);
            Var("v2-state-fg-danger", redScale[4]);
            Var("v2-state-border-danger", redScale[8]);
            Var("v2-state-bg-info", accentScale[11]);
            Var("v2-state-fg-info", accentScale[4]);
            Var("v2-state-border-info", accentScale[8]);

            Var("v2-avatar-bg-gray", p.L3);
            Var("v2-avatar-border-gray", p.BorderStrong);
            Var("v2-avatar-bg-blue", accentScale[10]);
            Var("v2-avatar-border-blue", accentScale[5]);
            Var("v2-avatar-bg-green", greenScale[10]);
            Var("v2-avatar-border-green", greenScale[5]);
            Var("v2-avatar-bg-red", redScale[10]);
            Var("v2-avatar-border-red", redScale[5]);
            Var("v2-avatar-bg-orange", orangeScale[10]);
            Var("v2-avatar-border-orange", orangeScale[5]);
            Var("v2-avatar-bg-yellow", yellowScale[10]);
            Var("v2-avatar-border-yellow", yellowScale[5]);
            Var("v2-avatar-bg-cyan", cyanScale[10]);
            Var("v2-avatar-border-cyan", cyanScale[5]);
            Var("v2-avatar-bg-purple", purpleScale[10]);
            Var("v2-avatar-border-purple", purpleScale[5]);
            Var("v2-avatar-bg-pink", pinkScale[10]);
            Var("v2-avatar-border-pink", pinkScale[5]);
        }
        else
        {
            Var("v2-background-bg-base", p.Base);
            Var("v2-background-bg-deep", p.Deep);
            Var("v2-background-bg-layer-01", p.L1);
            Var("v2-background-bg-layer-02", p.L2);
            Var("v2-background-bg-layer-03", p.L3);
            Var("v2-background-bg-layer-04", p.L4);
            Var("v2-background-bg-inverse", p.Text);
            Var("v2-background-bg-contrast", p.Text);
            Var("v2-background-bg-accent", accentScale[5]);
            Var("v2-background-bg-button-neutral", p.Base);

            Var("v2-text-text-base", p.Text);
            Var("v2-text-text-muted", p.Muted);
            Var("v2-text-text-faint", p.Faint);
            Var("v2-text-text-inverse", p.Base);
            Var("v2-text-text-contrast", p.Base);
            Var("v2-text-text-accent", accentScale[5]);
            Var("v2-text-text-accent-hover", accentScale[6]);
            Var("v2-text-text-code-accent", accentScale[8]);
            Var("v2-text-text-code-path", accentScale[8]);

            Var("v2-icon-icon-base", p.IconBase);
            Var("v2-icon-icon-muted", p.Muted);
            Var("v2-icon-icon-faint", p.Faint);
            Var("v2-icon-icon-inverse", p.Base);
            Var("v2-icon-icon-contrast", p.Base);
            Var("v2-icon-icon-accent", accentScale[5]);
            Var("v2-icon-icon-accent-hover", accentScale[6]);

            Var("v2-border-border-base", p.Border);
            Var("v2-border-border-muted", p.BorderWeak);
            Var("v2-border-border-strong", p.BorderStrong);
            Var("v2-border-border-inverse", p.Text);
            Var("v2-border-border-focus", accentScale[4]);

            VarA("v2-overlay-simple-overlay-hover", Rgb.Black, 0.045);
            VarA("v2-overlay-simple-overlay-pressed", Rgb.Black, 0.08);
            VarA("v2-overlay-simple-overlay-contrast-hover", Rgb.White, 0.20);
            VarA("v2-overlay-simple-overlay-contrast-pressed", Rgb.White, 0.34);
            VarA("v2-overlay-simple-overlay-scrim", Rgb.Black, 0.40);
            Var("v2-overlay-simple-tab-active-scrim", p.Base);
            Var("v2-overlay-simple-tab-hover-scrim", p.L2);
            Var("v2-overlay-simple-tab-scrim", p.Deep);

            Var("v2-state-bg-success", greenScale[0]);
            Var("v2-state-fg-success", greenScale[7]);
            Var("v2-state-border-success", greenScale[2]);
            Var("v2-state-bg-warning", yellowScale[0]);
            Var("v2-state-fg-warning", yellowScale[7]);
            Var("v2-state-border-warning", yellowScale[2]);
            Var("v2-state-bg-danger", redScale[0]);
            Var("v2-state-fg-danger", redScale[7]);
            Var("v2-state-border-danger", redScale[2]);
            Var("v2-state-bg-info", accentScale[1]);
            Var("v2-state-fg-info", accentScale[7]);
            Var("v2-state-border-info", accentScale[2]);

            Var("v2-avatar-bg-gray", p.L3);
            Var("v2-avatar-border-gray", p.BorderStrong);
            Var("v2-avatar-bg-blue", accentScale[5]);
            Var("v2-avatar-border-blue", accentScale[8]);
            Var("v2-avatar-bg-green", greenScale[5]);
            Var("v2-avatar-border-green", greenScale[8]);
            Var("v2-avatar-bg-red", redScale[5]);
            Var("v2-avatar-border-red", redScale[8]);
            Var("v2-avatar-bg-orange", orangeScale[5]);
            Var("v2-avatar-border-orange", orangeScale[8]);
            Var("v2-avatar-bg-yellow", yellowScale[5]);
            Var("v2-avatar-border-yellow", yellowScale[8]);
            Var("v2-avatar-bg-cyan", cyanScale[5]);
            Var("v2-avatar-border-cyan", cyanScale[8]);
            Var("v2-avatar-bg-purple", purpleScale[5]);
            Var("v2-avatar-border-purple", purpleScale[8]);
            Var("v2-avatar-bg-pink", pinkScale[5]);
            Var("v2-avatar-border-pink", pinkScale[8]);
        }

        // ---------- legacy tokens ----------
        Var("background-base", p.Deep);
        Var("background-weak", dark ? p.Deep.Shade(0.18) : p.L1);
        Var("background-strong", p.Base);
        Var("background-stronger", p.L1);

        VarA("surface-base", dark ? Rgb.White : Rgb.Black, dark ? 0.04 : 0.035);
        VarA("base", dark ? Rgb.White : Rgb.Black, dark ? 0.045 : 0.04);
        VarA("base2", dark ? Rgb.White : Rgb.Black, dark ? 0.045 : 0.04);
        VarA("base3", dark ? Rgb.White : Rgb.Black, dark ? 0.045 : 0.04);
        VarA("surface-base-hover", dark ? Rgb.White : Rgb.Black, dark ? 0.07 : 0.06);
        VarA("surface-base-active", dark ? Rgb.White : Rgb.Black, dark ? 0.10 : 0.09);
        VarA("surface-base-interactive-active", p.Accent, 0.18);
        VarA("surface-inset-base", dark ? Rgb.Black : Rgb.White, dark ? 0.35 : 0.45);
        VarA("surface-inset-base-hover", dark ? Rgb.Black : Rgb.White, dark ? 0.35 : 0.45);
        VarA("surface-inset-strong", dark ? Rgb.Black : Rgb.White, dark ? 0.6 : 0.7);
        VarA("surface-inset-strong-hover", dark ? Rgb.Black : Rgb.White, dark ? 0.6 : 0.7);
        Var("surface-raised-base", dark ? Rgb.Mix(p.Base, Rgb.White, 0.055) : p.Base);
        Var("surface-raised-base-hover", dark ? Rgb.Mix(p.Base, Rgb.White, 0.085) : Rgb.Mix(p.Base, Rgb.Black, 0.02));
        Var("surface-raised-base-active", dark ? Rgb.Mix(p.Base, Rgb.White, 0.12) : Rgb.Mix(p.Base, Rgb.Black, 0.04));
        Var("surface-raised-strong", p.Base);
        Var("surface-raised-strong-hover", dark ? Rgb.Mix(p.Base, Rgb.White, 0.04) : p.Base);
        Var("surface-raised-stronger", p.L1);
        Var("surface-raised-stronger-hover", p.L2);
        Var("surface-weak", p.L1);
        Var("surface-weaker", p.L2);
        Var("surface-strong", dark ? p.L4 : Rgb.White);
        Var("surface-float-base", p.L1);
        Var("surface-float-base-hover", p.L2);
        Var("surface-raised-stronger-non-alpha", p.L1);
        Var("surface-brand-base", accentScale[3]);
        Var("surface-brand-hover", accentScale[2]);
        Var("surface-interactive-base", p.AccentSoft);
        Var("surface-interactive-hover", Rgb.Mix(p.Base, p.Accent, 0.22));
        Var("surface-interactive-weak", Rgb.Mix(p.Base, p.Accent, 0.08));
        Var("surface-interactive-weak-hover", Rgb.Mix(p.Base, p.Accent, 0.14));
        Var("surface-success-base", Rgb.Mix(p.Base, p.Green, dark ? 0.16 : 0.10));
        Var("surface-success-weak", Rgb.Mix(p.Base, p.Green, 0.07));
        Var("surface-success-strong", p.Green);
        Var("surface-warning-base", Rgb.Mix(p.Base, p.Yellow, dark ? 0.16 : 0.10));
        Var("surface-warning-weak", Rgb.Mix(p.Base, p.Yellow, 0.07));
        Var("surface-warning-strong", p.Yellow);
        Var("surface-critical-base", Rgb.Mix(p.Base, p.Red, dark ? 0.16 : 0.10));
        Var("surface-critical-weak", Rgb.Mix(p.Base, p.Red, 0.07));
        Var("surface-critical-strong", p.Red);
        Var("surface-info-base", Rgb.Mix(p.Base, p.Purple, dark ? 0.16 : 0.10));
        Var("surface-info-weak", Rgb.Mix(p.Base, p.Purple, 0.07));
        Var("surface-info-strong", p.Purple);
        Var("surface-diff-unchanged-base", p.Base);
        Var("surface-diff-skip-base", p.Deep);
        Var("surface-diff-hidden-base", Rgb.Mix(p.Base, p.Accent, 0.10));
        Var("surface-diff-hidden-weak", Rgb.Mix(p.Base, p.Accent, 0.05));
        Var("surface-diff-hidden-weaker", Rgb.Mix(p.Base, p.Accent, 0.03));
        Var("surface-diff-hidden-strong", Rgb.Mix(p.Base, p.Accent, 0.18));
        Var("surface-diff-hidden-stronger", p.Accent);
        Var("surface-diff-add-base", Rgb.Mix(p.Base, p.Green, dark ? 0.14 : 0.12));
        Var("surface-diff-add-weak", Rgb.Mix(p.Base, p.Green, 0.09));
        Var("surface-diff-add-weaker", Rgb.Mix(p.Base, p.Green, 0.06));
        Var("surface-diff-add-strong", Rgb.Mix(p.Base, p.Green, 0.18));
        Var("surface-diff-add-stronger", Rgb.Mix(p.Green, p.Base, 0.25));
        Var("surface-diff-delete-base", Rgb.Mix(p.Base, p.Red, dark ? 0.14 : 0.10));
        Var("surface-diff-delete-weak", Rgb.Mix(p.Base, p.Red, 0.09));
        Var("surface-diff-delete-weaker", Rgb.Mix(p.Base, p.Red, 0.06));
        Var("surface-diff-delete-strong", Rgb.Mix(p.Base, p.Red, 0.18));
        Var("surface-diff-delete-stronger", Rgb.Mix(p.Red, p.Base, 0.25));

        Var("text-base", p.Text);
        Var("text-weak", p.Muted);
        Var("text-weaker", p.Faint);
        Var("text-strong", p.TextStrong);
        Var("text-stronger", p.TextStrong);
        Var("text-invert-base", p.Deep);
        Var("text-invert-weak", Rgb.Mix(p.Deep, p.Text, 0.25));
        Var("text-invert-weaker", Rgb.Mix(p.Deep, p.Text, 0.15));
        Var("text-invert-strong", p.Deep.Shade(dark ? 0.2 : 0));
        Var("text-interactive-base", dark ? accentScale[3] : accentScale[5]);
        Var("text-on-brand-base", p.OnAccent);
        Var("text-on-interactive-base", p.OnAccent);
        Var("text-on-interactive-weak", p.OnAccent);
        Var("text-on-success-base", p.Green);
        Var("text-on-warning-base", p.OnAccent);
        Var("text-on-info-base", p.OnAccent);
        Var("text-on-critical-base", p.Red);
        Var("text-on-critical-weak", Rgb.Mix(p.Red, p.Base, 0.25));
        Var("text-on-critical-strong", Rgb.Mix(p.Base, p.Red, 0.15));
        Var("text-diff-add-base", p.Green);
        Var("text-diff-delete-base", p.Red);
        Var("text-diff-delete-strong", Rgb.Mix(p.Red, p.Base, 0.3));
        Var("text-diff-add-strong", Rgb.Mix(p.Green, p.Base, 0.3));

        Var("border-base", p.Border);
        Var("border-hover", Rgb.Mix(p.Border, p.Text, 0.15));
        Var("border-active", Rgb.Mix(p.Border, p.Text, 0.25));
        Var("border-selected", p.Accent);
        Var("border-disabled", p.BorderWeak);
        Var("border-focus", p.Accent);
        Var("border-weak-base", p.BorderWeak);
        Var("border-weak-hover", Rgb.Mix(p.BorderWeak, p.Text, 0.12));
        Var("border-weak-active", Rgb.Mix(p.BorderWeak, p.Text, 0.20));
        Var("border-weak-selected", Rgb.Mix(p.Base, p.Accent, 0.35));
        Var("border-weak-focus", Rgb.Mix(p.BorderWeak, p.Text, 0.20));
        Var("border-weak-disabled", p.BorderWeak);
        Var("border-strong-base", p.BorderStrong);
        Var("border-strong-hover", Rgb.Mix(p.BorderStrong, p.Text, 0.12));
        Var("border-strong-active", p.BorderStrong);
        Var("border-strong-selected", Rgb.Mix(p.Base, p.Accent, 0.45));
        Var("border-strong-focus", p.BorderStrong);
        Var("border-strong-disabled", p.BorderWeak);
        Var("border-weaker-base", p.BorderWeak);
        Var("border-weaker-hover", p.BorderWeak);
        Var("border-weaker-active", p.BorderWeak);
        Var("border-weaker-selected", p.BorderWeak);
        Var("border-weaker-focus", p.BorderWeak);
        Var("border-weaker-disabled", p.BorderWeak);
        Var("border-interactive-base", Rgb.Mix(p.Base, p.Accent, 0.55));
        Var("border-interactive-hover", Rgb.Mix(p.Base, p.Accent, 0.70));
        Var("border-interactive-active", p.Accent);
        Var("border-interactive-selected", p.Accent);
        Var("border-interactive-focus", p.Accent);
        Var("border-interactive-disabled", p.BorderWeak);
        Var("border-success-base", Rgb.Mix(p.Base, p.Green, 0.5));
        Var("border-success-hover", Rgb.Mix(p.Base, p.Green, 0.6));
        Var("border-success-selected", p.Green);
        Var("border-warning-base", Rgb.Mix(p.Base, p.Yellow, 0.5));
        Var("border-warning-hover", Rgb.Mix(p.Base, p.Yellow, 0.6));
        Var("border-warning-selected", p.Yellow);
        Var("border-critical-base", Rgb.Mix(p.Base, p.Red, 0.5));
        Var("border-critical-hover", Rgb.Mix(p.Base, p.Red, 0.6));
        Var("border-critical-selected", p.Red);
        Var("border-info-base", Rgb.Mix(p.Base, p.Purple, 0.5));
        Var("border-info-hover", Rgb.Mix(p.Base, p.Purple, 0.6));
        Var("border-info-selected", p.Purple);
        Var("border-color", p.Text);

        Var("icon-base", p.IconBase);
        Var("icon-hover", p.Text);
        Var("icon-active", p.TextStrong);
        Var("icon-selected", p.TextStrong);
        Var("icon-disabled", p.Faint);
        Var("icon-focus", p.TextStrong);
        Var("icon-invert-base", p.Deep);
        Var("icon-weak-base", p.Muted);
        Var("icon-weak-hover", p.IconBase);
        Var("icon-weak-active", p.Text);
        Var("icon-weak-selected", p.Text);
        Var("icon-weak-disabled", p.Faint);
        Var("icon-weak-focus", p.Text);
        Var("icon-strong-base", p.TextStrong);
        Var("icon-strong-hover", p.Text);
        Var("icon-strong-active", p.TextStrong);
        Var("icon-strong-selected", p.TextStrong);
        Var("icon-strong-disabled", p.Faint);
        Var("icon-strong-focus", p.TextStrong);
        Var("icon-brand-base", p.TextStrong);
        Var("icon-interactive-base", p.Accent);
        Var("icon-success-base", p.Green);
        Var("icon-warning-base", p.Yellow);
        Var("icon-critical-base", p.Red);
        Var("icon-info-base", p.Purple);
        Var("icon-on-brand-base", p.OnAccent);
        Var("icon-on-interactive-base", p.OnAccent);
        Var("icon-diff-add-base", p.Green);
        Var("icon-diff-delete-base", p.Red);
        Var("icon-diff-modified-base", p.Orange);

        // syntax
        Var("syntax-comment", p.SyntaxComment);
        Var("syntax-regexp", p.SyntaxString);
        Var("syntax-string", p.SyntaxString);
        Var("syntax-keyword", p.SyntaxKeyword);
        Var("syntax-primitive", p.SyntaxPrimitive);
        Var("syntax-operator", p.SyntaxOperator);
        Var("syntax-variable", p.SyntaxVariable);
        Var("syntax-property", p.SyntaxProperty);
        Var("syntax-type", p.SyntaxType);
        Var("syntax-constant", p.SyntaxConstant);
        Var("syntax-punctuation", p.Muted);
        Var("syntax-object", p.Text);
        Var("syntax-success", p.Green);
        Var("syntax-warning", p.Yellow);
        Var("syntax-critical", p.Red);
        Var("syntax-info", p.Purple);
        Var("syntax-diff-add", p.Green);
        Var("syntax-diff-delete", p.Red);
        Var("syntax-diff-unknown", p.Orange);

        // avatars (legacy)
        Var("avatar-background-pink", Rgb.Mix(p.Base, p.Pink, 0.15));
        Var("avatar-background-mint", Rgb.Mix(p.Base, p.Green, 0.15));
        Var("avatar-background-orange", Rgb.Mix(p.Base, p.Orange, 0.15));
        Var("avatar-background-purple", Rgb.Mix(p.Base, p.Purple, 0.15));
        Var("avatar-background-cyan", Rgb.Mix(p.Base, p.Cyan, 0.15));
        Var("avatar-background-lime", Rgb.Mix(p.Base, p.Green, 0.10));
        Var("avatar-text-pink", p.Pink);
        Var("avatar-text-mint", p.Green);
        Var("avatar-text-orange", p.Orange);
        Var("avatar-text-purple", p.Purple);
        Var("avatar-text-cyan", p.Cyan);
        Var("avatar-text-lime", p.Green);

        // fonts + radii
        var sans = FontFamilyValue(p.Sans);
        var mono = FontFamilyValue(p.Mono);
        VarS("font-family-sans", sans);
        VarS("font-family-text", sans);
        VarS("font-family-mono", mono);
        VarS("font-sans", sans);
        VarS("font-mono", mono);
        VarS("font-size-base", p.FontSize.ToString("0.#") + "px");
        VarS("font-size-small", Math.Max(9, p.FontSize - 1).ToString("0.#") + "px");
        VarS("font-size-large", (p.FontSize + 2).ToString("0.#") + "px");
        VarS("font-size-x-large", (p.FontSize + 6).ToString("0.#") + "px");
        VarS("radius-xs", (p.Radius * 0.25).ToString("0.##") + "px");
        VarS("radius-sm", (p.Radius * 0.5).ToString("0.##") + "px");
        VarS("radius-md", p.Radius.ToString("0.##") + "px");
        VarS("radius-lg", (p.Radius * 1.333).ToString("0.##") + "px");
        VarS("radius-xl", (p.Radius * 1.666).ToString("0.##") + "px");

        sb.Append("}\n");

        if (hasWallpaper)
        {
            var opacity = Math.Clamp(wallpaper?.PanelOpacity ?? cfg.WallpaperPanelOpacity, 0.15, 1.0);
            var deepAlpha = Math.Clamp(opacity * 0.55, 0.08, 1.0);
            var baseAlpha = Math.Clamp(opacity * 0.72, 0.10, 1.0);
            var layerAlpha = Math.Clamp(opacity, 0.12, 1.0);

            // Les surfaces deviennent translucides pour laisser respirer l'image.
            sb.Append("\n/* Fond d'écran injecté */\n:root {\n");
            void VarBg(string name, Rgb c, double a)
                => sb.Append("  --").Append(name).Append(": ").Append(c.HexAlpha(a)).Append(" !important;\n");

            VarBg("v2-background-bg-deep", p.Deep, deepAlpha);
            VarBg("v2-background-bg-base", p.Base, baseAlpha);
            VarBg("v2-background-bg-layer-01", p.L1, layerAlpha);
            VarBg("v2-background-bg-layer-02", p.L2, layerAlpha);
            VarBg("v2-background-bg-layer-03", p.L3, layerAlpha);
            VarBg("v2-background-bg-layer-04", p.L4, layerAlpha);
            VarBg("v2-background-bg-button-neutral", Rgb.Mix(p.Base, Rgb.White, dark ? 0.06 : 0.0), layerAlpha);
            VarBg("v2-overlay-simple-tab-active-scrim", p.L1, layerAlpha);
            VarBg("v2-overlay-simple-tab-hover-scrim", p.L2, layerAlpha);
            VarBg("v2-overlay-simple-tab-scrim", p.Deep, deepAlpha);

            VarBg("background-base", p.Deep, deepAlpha);
            VarBg("background-weak", dark ? p.Deep.Shade(0.18) : p.L1, baseAlpha);
            VarBg("background-strong", p.Base, baseAlpha);
            VarBg("background-stronger", p.L1, layerAlpha);
            VarBg("surface-raised-strong", p.Base, layerAlpha);
            VarBg("surface-raised-stronger", p.L1, layerAlpha);
            VarBg("surface-weak", p.L1, layerAlpha);
            VarBg("surface-weaker", p.L2, layerAlpha);
            VarBg("surface-float-base", p.L1, layerAlpha);
            VarBg("surface-float-base-hover", p.L2, layerAlpha);
            VarBg("surface-raised-stronger-non-alpha", p.L1, layerAlpha);
            sb.Append("}\n");

            // Les couches d'image sont gérées à part (style « ocx-wall-style »)
            // pour ne pas rejouer l'animation à chaque heartbeat.
        }

        // Important : sans cette neutralisation, la couleur de fond
        // recouvre complètement le fond d'écran.
        sb.Append("html { background-color: ").Append(p.Deep.Hex).Append(" !important; }\n");
        sb.Append("html, body { background-image: none !important; }\n");
        sb.Append("body { background-color: transparent !important; }\n");
        sb.Append("#root, #app, #app-root, [data-reactroot], body > div { background-color: transparent !important; }\n");
        if (!hasWallpaper)
        {
            sb.Append("html::before, html::after { content: none !important; background-image: none !important; }\n");
        }

        sb.Append("::selection { background: ").Append(p.Accent.HexAlpha(0.35)).Append(" !important; }\n");
        if (!string.IsNullOrWhiteSpace(cfg.ExtraCss))
        {
            sb.Append("\n/* CSS personnalisé */\n").Append(cfg.ExtraCss).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>
    /// CSS des couches d'image du fond d'écran. Injecté dans un style séparé
    /// (« ocx-wall-style ») pour ne pas rejouer la transition à chaque heartbeat.
    /// </summary>
    public static string BuildWallpaperCss(SkinConfig cfg, WallpaperRender wallpaper)
    {
        var p = Resolve(cfg);
        var sb = new StringBuilder(16 * 1024 + wallpaper.DataUri.Length);

        var dim = Math.Clamp(wallpaper.Dim, 0.0, 0.95);
        var blur = Math.Clamp(wallpaper.Blur, 0.0, 40.0);
        var dur = Math.Clamp(wallpaper.TransitionMs, 150, 8000);
        var effect = WallpaperTransitions.Pick(
            wallpaper.Transition,
            new Random(StableHash(wallpaper.DataUri)));

        var hasPrev = !string.IsNullOrWhiteSpace(wallpaper.PreviousDataUri)
                      && !string.Equals(wallpaper.PreviousDataUri, wallpaper.DataUri, StringComparison.Ordinal)
                      && effect != WallpaperTransitions.Cut;

        // Le zoom lent (Ken Burns) utilise « scale », le zoom de transition
        // utilise « transform » : les deux se cumulent sans se battre.
        var kenBurns = wallpaper.KenBurns
                       && effect != WallpaperTransitions.Zoom
                       && effect != WallpaperTransitions.Slide;

        var scrim = p.Deep.HexAlpha(dim);
        var inset = blur > 0
            ? "-" + (blur * 2).ToString("0", CultureInfo.InvariantCulture) + "px"
            : "0";
        var filter = blur > 0
            ? " filter: blur(" + blur.ToString("0.#", CultureInfo.InvariantCulture) + "px);"
            : "";
        var kb = kenBurns ? "ocx-wp-kb 52s ease-in-out infinite alternate" : null;

        string Anim(string? core)
        {
            if (core is null) return kb is null ? "" : " animation: " + kb + ";";
            return " animation: " + core + (kb is null ? "" : ", " + kb) + ";";
        }

        void Layer(string selector, string uri, int z)
        {
            sb.Append(selector).Append(" { content: \"\" !important; position: fixed !important;")
              .Append(" inset: ").Append(inset).Append(" !important; z-index: ").Append(z).Append(" !important;")
              .Append(" pointer-events: none !important;")
              .Append(" background-image: linear-gradient(").Append(scrim).Append(", ")
              .Append(scrim).Append("), url(\"").Append(uri).Append("\") !important;")
              // « 100% 100% » étire l'image pour remplir l'écran sans la recadrer.
              .Append(" background-size: 100% 100% !important; background-position: center center !important;")
              .Append(" background-repeat: no-repeat !important;")
              .Append(" transform-origin: center center;")
              .Append(" will-change: opacity, transform, scale;")
              .Append(filter).Append(" }\n");
        }

        sb.Append("/* OpenCode Skin — couches du fond d'écran */\n");

        // ::after (ancienne image) reste SOUS ::before (nouvelle image), elle-même
        // sous la couche vidéo (z-index -1).
        if (hasPrev) Layer("html::after", wallpaper.PreviousDataUri!, -3);
        else sb.Append("html::after { content: none !important; }\n");

        Layer("html::before", wallpaper.DataUri, -2);

        // Chaque transition anime LES DEUX couches : la nouvelle entre pendant
        // toute la durée, l'ancienne reste en place puis s'efface sur la fin.
        // Ainsi le fondu est visible quel que soit l'ordre de peinture réel des
        // pseudo-éléments, et l'ancienne image finit toujours à opacity 0.
        switch (effect)
        {
            case WallpaperTransitions.FadeBlack when hasPrev:
                sb.Append("html::after { animation: ocx-wp-out-black ")
                  .Append(dur).Append("ms ease-in-out both; }\n");
                sb.Append("html::before {")
                  .Append(Anim("ocx-wp-in-black " + dur + "ms ease-in-out both")).Append(" }\n");
                sb.Append("@keyframes ocx-wp-out-black { 0% { opacity: 1 } 45% { opacity: 0 } 100% { opacity: 0 } }\n");
                sb.Append("@keyframes ocx-wp-in-black { 0% { opacity: 0 } 55% { opacity: 0 } 100% { opacity: 1 } }\n");
                break;

            case WallpaperTransitions.Zoom when hasPrev:
                sb.Append("html::before {")
                  .Append(Anim("ocx-wp-zoom-in " + dur + "ms cubic-bezier(.22,.61,.36,1) both")).Append(" }\n");
                sb.Append("html::after { animation: ocx-wp-zoom-out ")
                  .Append(dur).Append("ms cubic-bezier(.22,.61,.36,1) both; }\n");
                sb.Append("@keyframes ocx-wp-zoom-in { 0% { opacity: 0; transform: scale(1.16) }")
                  .Append(" 100% { opacity: 1; transform: scale(1) } }\n");
                sb.Append("@keyframes ocx-wp-zoom-out { 0%, 55% { opacity: 1; transform: scale(1) }")
                  .Append(" 100% { opacity: 0; transform: scale(.94) } }\n");
                break;

            case WallpaperTransitions.Slide when hasPrev:
                // La nouvelle couche glisse par-dessus l'ancienne, qui s'efface.
                sb.Append("html::before {")
                  .Append(Anim("ocx-wp-slide-in " + dur + "ms cubic-bezier(.22,.61,.36,1) both")).Append(" }\n");
                sb.Append("html::after { animation: ocx-wp-slide-out ")
                  .Append(dur).Append("ms cubic-bezier(.22,.61,.36,1) both; }\n");
                sb.Append("@keyframes ocx-wp-slide-in { 0% { opacity: 0; transform: translateX(60%) }")
                  .Append(" 100% { opacity: 1; transform: translateX(0) } }\n");
                sb.Append("@keyframes ocx-wp-slide-out { 0%, 55% { opacity: 1; transform: translateX(0) }")
                  .Append(" 100% { opacity: 0; transform: translateX(-40%) } }\n");
                break;

            case WallpaperTransitions.Fade when hasPrev:
            default:
                if (hasPrev)
                {
                    sb.Append("html::before {")
                      .Append(Anim("ocx-wp-fade-in " + dur + "ms ease-out both")).Append(" }\n");
                    sb.Append("html::after { animation: ocx-wp-fade-out ")
                      .Append(dur).Append("ms ease-in both; }\n");
                    sb.Append("@keyframes ocx-wp-fade-in { 0% { opacity: 0 } 100% { opacity: 1 } }\n");
                    sb.Append("@keyframes ocx-wp-fade-out { 0%, 55% { opacity: 1 } 100% { opacity: 0 } }\n");
                }
                break;
        }

        if (kenBurns)
        {
            if (!hasPrev)
            {
                sb.Append("html::before {").Append(Anim(null)).Append(" }\n");
            }
            sb.Append("@keyframes ocx-wp-kb { from { scale: 1 } to { scale: 1.08 } }\n");
        }

        return sb.ToString();
    }

    /// <summary>Hash stable (FNV-1a tronqué) : l'effet « aléatoire » ne change pas
    /// tant que l'image ne change pas.</summary>
    internal static int StableHash(string value)
    {
        unchecked
        {
            var h = (int)2166136261;
            var n = Math.Min(value.Length, 2048);
            for (var i = 0; i < n; i++) h = (h ^ value[i]) * 16777619;
            return (h ^ value.Length) * 16777619;
        }
    }

    private static string FontFamilyValue(string family)
    {
        var f = (family ?? "").Trim();
        if (f.Length == 0) return "\"Segoe UI\", system-ui, sans-serif";
        if (f.Contains(',')) return f; // already a stack
        return "\"" + f.Replace("\"", "") + "\", system-ui, sans-serif";
    }

    private static void AppendScale(StringBuilder sb, string prefix, Rgb[]? scale)
    {
        if (scale == null) return;
        var names = new[] { "100", "200", "300", "400", "500", "600", "700", "800", "900", "1000", "1100", "1200" };
        for (var i = 0; i < names.Length; i++)
        {
            sb.Append("  --").Append(prefix).Append('-').Append(names[i]).Append(": ")
              .Append(scale[i].Hex).Append(" !important;\n");
        }
    }
}
