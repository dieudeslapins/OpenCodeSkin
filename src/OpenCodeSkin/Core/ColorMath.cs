using System.Globalization;

namespace OpenCodeSkin.Core;

/// <summary>Small RGB color helper (sRGB), independent from WPF types.</summary>
public readonly struct Rgb : IEquatable<Rgb>
{
    public readonly byte R;
    public readonly byte G;
    public readonly byte B;

    public Rgb(byte r, byte g, byte b)
    {
        R = r;
        G = g;
        B = b;
    }

    public static readonly Rgb White = new(255, 255, 255);
    public static readonly Rgb Black = new(0, 0, 0);

    public static Rgb Parse(string? value, Rgb fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var s = value.Trim().TrimStart('#');
        try
        {
            if (s.Length == 3)
            {
                return new Rgb(
                    (byte)(Convert.ToInt32(new string(s[0], 2), 16)),
                    (byte)(Convert.ToInt32(new string(s[1], 2), 16)),
                    (byte)(Convert.ToInt32(new string(s[2], 2), 16)));
            }
            if (s.Length is 6 or 8)
            {
                return new Rgb(
                    (byte)Convert.ToInt32(s.Substring(0, 2), 16),
                    (byte)Convert.ToInt32(s.Substring(2, 2), 16),
                    (byte)Convert.ToInt32(s.Substring(4, 2), 16));
            }
        }
        catch
        {
            // ignore, fall through
        }
        return fallback;
    }

    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    public string HexAlpha(double alpha)
    {
        var a = (int)Math.Round(Math.Clamp(alpha, 0, 1) * 255);
        return $"#{R:X2}{G:X2}{B:X2}{a:X2}";
    }

    /// <summary>Relative luminance, 0..1.</summary>
    public double Luminance
    {
        get
        {
            static double Ch(byte v)
            {
                var c = v / 255.0;
                return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Ch(R) + 0.7152 * Ch(G) + 0.0722 * Ch(B);
        }
    }

    public double Contrast(Rgb other)
    {
        var a = Luminance;
        var b = other.Luminance;
        var hi = Math.Max(a, b);
        var lo = Math.Min(a, b);
        return (hi + 0.05) / (lo + 0.05);
    }

    public static Rgb Mix(Rgb a, Rgb b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new Rgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    public Rgb Tint(double amount) => Mix(this, White, amount);
    public Rgb Shade(double amount) => Mix(this, Black, amount);

    public (double H, double S, double L) ToHsl()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        double h = 0, s = 0;
        var d = max - min;
        if (d > 0.0001)
        {
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
        }
        return (h, s, l);
    }

    public static Rgb FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);
        if (s <= 0.0001)
        {
            var v = (byte)Math.Round(l * 255);
            return new Rgb(v, v, v);
        }
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var hp = h / 60;
        var x = c * (1 - Math.Abs(hp % 2 - 1));
        double r1 = 0, g1 = 0, b1 = 0;
        switch ((int)Math.Floor(hp) % 6)
        {
            case 0: r1 = c; g1 = x; break;
            case 1: r1 = x; g1 = c; break;
            case 2: g1 = c; b1 = x; break;
            case 3: g1 = x; b1 = c; break;
            case 4: r1 = x; b1 = c; break;
            default: r1 = c; b1 = x; break;
        }
        var m = l - c / 2;
        return new Rgb(
            (byte)Math.Round((r1 + m) * 255),
            (byte)Math.Round((g1 + m) * 255),
            (byte)Math.Round((b1 + m) * 255));
    }

    public Rgb WithLightness(double l)
    {
        var (h, s, _) = ToHsl();
        return FromHsl(h, s, l);
    }

    public Rgb WithSaturation(double s)
    {
        var (h, _, l) = ToHsl();
        return FromHsl(h, s, l);
    }

    public Rgb Rotate(double degrees)
    {
        var (h, s, l) = ToHsl();
        return FromHsl(h + degrees, s, l);
    }

    public override string ToString() => Hex;

    public bool Equals(Rgb other) => R == other.R && G == other.G && B == other.B;
    public override bool Equals(object? obj) => obj is Rgb other && Equals(other);
    public override int GetHashCode() => (R << 16) | (G << 8) | B;

    public static Rgb FromHexOr(string? s, Rgb fallback) => Parse(s, fallback);
}
