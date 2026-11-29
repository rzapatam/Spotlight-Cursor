using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using SpotlightCursor.Models;
using SpotlightCursor.Native;

namespace SpotlightCursor.Services;

public sealed class SystemCursorService : IDisposable
{
    private readonly SettingsService _settingsService;
    private bool _isApplied;
    private bool _disposed;

    public SystemCursorService(SettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    public bool IsApplied => _isApplied;

    public void RecoverIfFlagged()
    {
        if (_settingsService.HasCursorModifiedFlag())
        {
            RestoreOriginal();
        }
    }

    public void Apply(AppSettings settings)
    {
        if (_disposed) return;

        int size = settings.SystemCursorSizePx;
        string colorHex = settings.SyncSystemCursorWithAppearance
            ? settings.PrimaryColorHex
            : "#FFD500";
        double opacity = settings.SyncSystemCursorWithAppearance
            ? Math.Max(0.35, settings.Opacity)
            : 0.60;
        HighlightMode mode = settings.Mode == HighlightMode.Spotlight
            ? HighlightMode.Ring
            : settings.Mode;

        _settingsService.SetCursorModifiedFlag(true);

        bool anyApplied = false;
        anyApplied |= ApplySingleCursor(Win32Constants.OCR_NORMAL, size, colorHex, opacity, mode, CursorGlyphKind.Arrow);
        anyApplied |= ApplySingleCursor(Win32Constants.OCR_HAND, size, colorHex, opacity, mode, CursorGlyphKind.Hand);
        anyApplied |= ApplySingleCursor(Win32Constants.OCR_IBEAM, size, colorHex, opacity, mode, CursorGlyphKind.IBeam);

        _isApplied = anyApplied;
        if (!anyApplied)
        {
            _settingsService.SetCursorModifiedFlag(false);
        }
    }

    public void RestoreOriginal()
    {
        try
        {
            Win32Native.SystemParametersInfo(Win32Constants.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
        }
        finally
        {
            _isApplied = false;
            _settingsService.SetCursorModifiedFlag(false);
        }
    }

    public static bool SelfTestSynthesizeAndDestroy(int size = 64)
    {
        IntPtr hCur = CreateArgbCursor(size, "#FFD500", 0.55, HighlightMode.Halo, CursorGlyphKind.Arrow);
        if (hCur == IntPtr.Zero) return false;
        return Win32Native.DestroyIcon(hCur);
    }

    private static bool ApplySingleCursor(
        uint ocrId,
        int size,
        string colorHex,
        double opacity,
        HighlightMode mode,
        CursorGlyphKind glyph)
    {
        IntPtr hCur = CreateArgbCursor(size, colorHex, opacity, mode, glyph);
        if (hCur == IntPtr.Zero) return false;

        // SetSystemCursor takes ownership of hCur on success; only destroy on failure.
        if (!Win32Native.SetSystemCursor(hCur, ocrId))
        {
            Win32Native.DestroyIcon(hCur);
            return false;
        }
        return true;
    }

    private static IntPtr CreateArgbCursor(
        int size,
        string colorHex,
        double opacity,
        HighlightMode mode,
        CursorGlyphKind glyph)
    {
        int hotspot = size / 2;
        using var bmp = RenderCursorBitmap(size, hotspot, colorHex, opacity, mode, glyph);

        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = size,
                biHeight = -size, // Top-down DIB
                biPlanes = 1,
                biBitCount = 32,
                biCompression = Win32Constants.BI_RGB,
                biSizeImage = (uint)(size * size * 4)
            }
        };

        IntPtr hbmColor = Win32Native.CreateDIBSection(
            IntPtr.Zero, ref bmi, Win32Constants.DIB_RGB_COLORS, out IntPtr bits, IntPtr.Zero, 0);
        if (hbmColor == IntPtr.Zero || bits == IntPtr.Zero)
        {
            if (hbmColor != IntPtr.Zero) Win32Native.DeleteObject(hbmColor);
            return IntPtr.Zero;
        }

        IntPtr hbmMask = Win32Native.CreateBitmap(size, size, 1, 1, IntPtr.Zero);
        if (hbmMask == IntPtr.Zero)
        {
            Win32Native.DeleteObject(hbmColor);
            return IntPtr.Zero;
        }

        try
        {
            var rect = new Rectangle(0, 0, size, size);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                int rowBytes = size * 4;
                byte[] buffer = new byte[rowBytes];
                for (int y = 0; y < size; y++)
                {
                    IntPtr srcRow = IntPtr.Add(data.Scan0, y * data.Stride);
                    IntPtr dstRow = IntPtr.Add(bits, y * rowBytes);
                    Marshal.Copy(srcRow, buffer, 0, rowBytes);
                    Marshal.Copy(buffer, 0, dstRow, rowBytes);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }

            var iconInfo = new ICONINFO
            {
                fIcon = false,
                xHotspot = hotspot,
                yHotspot = hotspot,
                hbmMask = hbmMask,
                hbmColor = hbmColor
            };

            return Win32Native.CreateIconIndirect(ref iconInfo);
        }
        finally
        {
            Win32Native.DeleteObject(hbmColor);
            Win32Native.DeleteObject(hbmMask);
        }
    }

    private static Bitmap RenderCursorBitmap(
        int size,
        int hotspot,
        string colorHex,
        double opacity,
        HighlightMode mode,
        CursorGlyphKind glyph)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        float pad = 3f;
        var haloRect = new RectangleF(pad, pad, size - 2 * pad, size - 2 * pad);
        Color baseColor = ColorHelper.ToDrawingColor(colorHex, 1.0);

        if (mode == HighlightMode.Ring)
        {
            using var pen = new Pen(Color.FromArgb((int)Math.Clamp(opacity * 255, 140, 245), baseColor), Math.Max(2.5f, size * 0.06f));
            g.DrawEllipse(pen, haloRect);
        }
        else if (mode == HighlightMode.Laser)
        {
            using var outer = new SolidBrush(Color.FromArgb(75, baseColor));
            g.FillEllipse(outer, haloRect);
            float coreR = size * 0.14f;
            using var core = new SolidBrush(Color.FromArgb(235, baseColor));
            g.FillEllipse(core, hotspot - coreR, hotspot - coreR, coreR * 2, coreR * 2);
        }
        else
        {
            int alpha = (int)Math.Clamp(opacity * 255, 65, 220);
            using var fill = new SolidBrush(Color.FromArgb(alpha, baseColor));
            g.FillEllipse(fill, haloRect);
            using var rim = new Pen(Color.FromArgb(Math.Min(255, alpha + 50), Color.White), 1.5f);
            g.DrawEllipse(rim, haloRect);
        }

        DrawPointerGlyph(g, hotspot, size, glyph);
        return bmp;
    }

    private static void DrawPointerGlyph(Graphics g, float hotspot, int size, CursorGlyphKind glyph)
    {
        float scale = size / 64f;
        using var fill = new SolidBrush(Color.White);
        using var outline = new Pen(Color.FromArgb(235, 20, 24, 32), Math.Max(1.4f, 1.8f * scale))
        {
            LineJoin = LineJoin.Round
        };

        if (glyph == CursorGlyphKind.IBeam)
        {
            float h = 11f * scale;
            float w = 4f * scale;
            g.DrawLine(outline, hotspot, hotspot - h, hotspot, hotspot + h);
            g.DrawLine(outline, hotspot - w, hotspot - h, hotspot + w, hotspot - h);
            g.DrawLine(outline, hotspot - w, hotspot + h, hotspot + w, hotspot + h);
            using var inner = new Pen(Color.White, Math.Max(1.0f, 1.2f * scale));
            g.DrawLine(inner, hotspot, hotspot - h, hotspot, hotspot + h);
            return;
        }

        if (glyph == CursorGlyphKind.Hand)
        {
            var handPts = new[]
            {
                new PointF(hotspot, hotspot),
                new PointF(hotspot, hotspot + 18f * scale),
                new PointF(hotspot + 4.5f * scale, hotspot + 14.2f * scale),
                new PointF(hotspot + 8.5f * scale, hotspot + 21f * scale),
                new PointF(hotspot + 11.8f * scale, hotspot + 19.4f * scale),
                new PointF(hotspot + 7.8f * scale, hotspot + 12.6f * scale),
                new PointF(hotspot + 13.8f * scale, hotspot + 12.2f * scale)
            };
            g.FillPolygon(fill, handPts);
            g.DrawPolygon(outline, handPts);
            return;
        }

        var arrowPts = new[]
        {
            new PointF(hotspot, hotspot),
            new PointF(hotspot, hotspot + 20f * scale),
            new PointF(hotspot + 4.8f * scale, hotspot + 15.5f * scale),
            new PointF(hotspot + 8.6f * scale, hotspot + 23f * scale),
            new PointF(hotspot + 12f * scale, hotspot + 21.3f * scale),
            new PointF(hotspot + 8.2f * scale, hotspot + 13.8f * scale),
            new PointF(hotspot + 14.5f * scale, hotspot + 13.8f * scale)
        };
        g.FillPolygon(fill, arrowPts);
        g.DrawPolygon(outline, arrowPts);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_isApplied)
        {
            RestoreOriginal();
        }
    }

    private enum CursorGlyphKind
    {
        Arrow,
        Hand,
        IBeam
    }
}
