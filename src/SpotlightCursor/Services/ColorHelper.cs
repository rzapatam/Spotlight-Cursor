using System;
using System.Globalization;
using System.Windows.Media;
using DrawingColor = System.Drawing.Color;

namespace SpotlightCursor.Services;

public static class ColorHelper
{
    public static string NormalizeHex(string? hex, string fallback = "#FFD500")
    {
        if (TryParseRgb(hex, out byte r, out byte g, out byte b))
        {
            return $"#{r:X2}{g:X2}{b:X2}";
        }
        return fallback;
    }

    public static bool TryParseRgb(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;
        if (string.IsNullOrWhiteSpace(hex)) return false;

        string clean = hex.Trim();
        if (clean.StartsWith('#')) clean = clean[1..];

        if (clean.Length == 8)
        {
            // Ignore incoming alpha prefix #AARRGGBB and keep RRGGBB.
            clean = clean[2..];
        }

        if (clean.Length != 6) return false;

        return byte.TryParse(clean[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
            && byte.TryParse(clean[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
            && byte.TryParse(clean[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b);
    }

    public static Color ToWpfColor(string? hex, double opacity = 1.0, string fallback = "#FFD500")
    {
        if (!TryParseRgb(hex, out byte r, out byte g, out byte b))
        {
            TryParseRgb(fallback, out r, out g, out b);
        }
        byte a = (byte)Math.Clamp(Math.Round(opacity * 255.0), 0, 255);
        return Color.FromArgb(a, r, g, b);
    }

    public static DrawingColor ToDrawingColor(string? hex, double opacity = 1.0, string fallback = "#FFD500")
    {
        if (!TryParseRgb(hex, out byte r, out byte g, out byte b))
        {
            TryParseRgb(fallback, out r, out g, out b);
        }
        int a = (int)Math.Clamp(Math.Round(opacity * 255.0), 0, 255);
        return DrawingColor.FromArgb(a, r, g, b);
    }

    public static DrawingColor ToDrawingColor(Color wpfColor) =>
        DrawingColor.FromArgb(wpfColor.A, wpfColor.R, wpfColor.G, wpfColor.B);
}
