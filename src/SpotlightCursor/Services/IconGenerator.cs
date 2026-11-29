using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SpotlightCursor.Native;

namespace SpotlightCursor.Services;

public static class IconGenerator
{
    public static Icon CreateTrayIcon(string accentHex, bool active, int size = 32)
    {
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float pad = Math.Max(1f, size * 0.06f);
            var bgRect = new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad);
            using (var bgBrush = new SolidBrush(Color.FromArgb(255, 22, 27, 40)))
            {
                g.FillEllipse(bgBrush, bgRect);
            }

            Color accent = active
                ? ColorHelper.ToDrawingColor(accentHex, 1.0)
                : Color.FromArgb(180, 145, 152, 165);

            float ringPad = size * 0.17f;
            var ringRect = new RectangleF(ringPad, ringPad, size - 2 * ringPad, size - 2 * ringPad);
            using (var fillBrush = new SolidBrush(Color.FromArgb(active ? 85 : 30, accent.R, accent.G, accent.B)))
            {
                g.FillEllipse(fillBrush, ringRect);
            }
            using (var ringPen = new Pen(accent, Math.Max(1.5f, size * 0.09f)))
            {
                g.DrawEllipse(ringPen, ringRect);
            }

            float s = size / 32f;
            var arrow = new[]
            {
                new PointF(12f * s, 9f * s),
                new PointF(12f * s, 23f * s),
                new PointF(15.5f * s, 19.7f * s),
                new PointF(18.2f * s, 25f * s),
                new PointF(20.6f * s, 23.8f * s),
                new PointF(17.8f * s, 18.7f * s),
                new PointF(22.5f * s, 18.7f * s)
            };
            using var arrowBrush = new SolidBrush(Color.White);
            using var arrowPen = new Pen(Color.FromArgb(220, 15, 20, 30), Math.Max(1f, 1.2f * s))
            {
                LineJoin = LineJoin.Round
            };
            g.FillPolygon(arrowBrush, arrow);
            g.DrawPolygon(arrowPen, arrow);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            Win32Native.DestroyIcon(hIcon);
        }
    }
}
