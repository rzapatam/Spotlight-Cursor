using System;
using System.Windows;
using System.Windows.Media;
using SpotlightCursor.Models;
using SpotlightCursor.Services;

namespace SpotlightCursor.Overlay;

public static class OverlayRenderer
{
    public static void Render(
        DrawingContext dc,
        Rect viewportDip,
        Point cursorDip,
        bool cursorInViewport,
        AppSettings settings,
        OverlayState state,
        long nowTickMs,
        Func<int, int, Point> mapPhysicalToDip,
        bool magnifierActive,
        double magnifierDiameterDip)
    {
        if (viewportDip.Width <= 0 || viewportDip.Height <= 0) return;

        if (settings.IsEnabled)
        {
            RenderMode(dc, viewportDip, cursorDip, cursorInViewport, settings, magnifierActive, magnifierDiameterDip);

            if (settings.ShowCrosshair && cursorInViewport)
            {
                RenderCrosshair(dc, viewportDip, cursorDip, settings);
            }
        }

        if (magnifierActive && cursorInViewport)
        {
            RenderMagnifierRing(dc, cursorDip, magnifierDiameterDip / 2.0, settings);
        }

        RenderRipples(dc, state, nowTickMs, mapPhysicalToDip);
        RenderPulses(dc, state, nowTickMs, mapPhysicalToDip);
    }

    private static void RenderMode(
        DrawingContext dc,
        Rect viewportDip,
        Point cursorDip,
        bool cursorInViewport,
        AppSettings settings,
        bool magnifierActive,
        double magnifierDiameterDip)
    {
        double radius = magnifierActive
            ? Math.Max(settings.Radius, (magnifierDiameterDip / 2.0) + 4.0)
            : settings.Radius;

        if (settings.Mode == HighlightMode.Spotlight)
        {
            var backdropBrush = new SolidColorBrush(Color.FromArgb(
                (byte)Math.Clamp(Math.Round(settings.SpotlightBackdropOpacity * 255.0), 0, 255),
                0, 0, 0));
            backdropBrush.Freeze();

            if (!cursorInViewport)
            {
                dc.DrawRectangle(backdropBrush, null, viewportDip);
                return;
            }

            var holeShape = magnifierActive ? HighlightShape.Circle : settings.Shape;
            Geometry fullRect = new RectangleGeometry(viewportDip);
            Geometry hole = CreateShapeGeometry(cursorDip, holeShape, radius);
            var combined = new CombinedGeometry(GeometryCombineMode.Exclude, fullRect, hole);
            combined.Freeze();

            dc.DrawGeometry(backdropBrush, null, combined);

            if (settings.ShowBorder && !magnifierActive)
            {
                var borderPen = CreatePen(settings.BorderColorHex, settings.Opacity, settings.BorderThickness);
                dc.DrawGeometry(null, borderPen, hole);
            }
            return;
        }

        if (!cursorInViewport || magnifierActive) return;

        Geometry shapeGeom = CreateShapeGeometry(cursorDip, settings.Shape, radius);

        switch (settings.Mode)
        {
            case HighlightMode.Halo:
            {
                var fill = CreateBrush(settings.PrimaryColorHex, settings.Opacity);
                var pen = settings.ShowBorder
                    ? CreatePen(settings.BorderColorHex, Math.Min(1.0, settings.Opacity + 0.35), settings.BorderThickness)
                    : null;
                dc.DrawGeometry(fill, pen, shapeGeom);
                break;
            }
            case HighlightMode.Ring:
            {
                var pen = CreatePen(settings.PrimaryColorHex, Math.Max(0.45, settings.Opacity), settings.BorderThickness);
                dc.DrawGeometry(null, pen, shapeGeom);
                break;
            }
            case HighlightMode.Laser:
            {
                Color c = ColorHelper.ToWpfColor(settings.PrimaryColorHex, 1.0);
                var grad = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.5, 0.5),
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5
                };
                grad.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(settings.Opacity * 255, 160, 255), 255, 255, 255), 0.0));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(settings.Opacity * 255, 140, 240), c.R, c.G, c.B), 0.35));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(40, c.R, c.G, c.B), 0.78));
                grad.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
                grad.Freeze();

                dc.DrawEllipse(grad, null, cursorDip, radius, radius);
                break;
            }
        }
    }

    private static void RenderCrosshair(DrawingContext dc, Rect viewportDip, Point cursorDip, AppSettings settings)
    {
        var pen = CreatePen(settings.PrimaryColorHex, Math.Max(0.35, settings.Opacity * 0.75), 1.5);
        dc.DrawLine(pen, new Point(viewportDip.Left, cursorDip.Y), new Point(viewportDip.Right, cursorDip.Y));
        dc.DrawLine(pen, new Point(cursorDip.X, viewportDip.Top), new Point(cursorDip.X, viewportDip.Bottom));
    }

    private static void RenderMagnifierRing(DrawingContext dc, Point cursorDip, double radiusDip, AppSettings settings)
    {
        var outerPen = CreatePen("#10141C", 0.75, 4.5);
        var innerPen = CreatePen(settings.MagnifierRingColorHex, 0.95, 2.5);
        dc.DrawEllipse(null, outerPen, cursorDip, radiusDip, radiusDip);
        dc.DrawEllipse(null, innerPen, cursorDip, radiusDip, radiusDip);
    }

    private static void RenderRipples(
        DrawingContext dc,
        OverlayState state,
        long nowTickMs,
        Func<int, int, Point> mapPhysicalToDip)
    {
        foreach (var ripple in state.Ripples)
        {
            double t = Math.Clamp((double)(nowTickMs - ripple.StartTickMs) / ripple.DurationMs, 0.0, 1.0);
            if (t >= 1.0) continue;

            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            double radius = 8.0 + (ripple.MaxRadius - 8.0) * eased;
            double alpha = (1.0 - t) * 0.90;

            Point center = mapPhysicalToDip(ripple.PhysicalX, ripple.PhysicalY);
            var pen = CreatePen(ripple.ColorHex, alpha, 3.2 - (1.4 * t));
            dc.DrawEllipse(null, pen, center, radius, radius);
        }
    }

    private static void RenderPulses(
        DrawingContext dc,
        OverlayState state,
        long nowTickMs,
        Func<int, int, Point> mapPhysicalToDip)
    {
        foreach (var pulse in state.Pulses)
        {
            double elapsed = nowTickMs - pulse.StartTickMs;
            if (elapsed < 0 || elapsed >= pulse.DurationMs) continue;

            Point center = mapPhysicalToDip(pulse.PhysicalX, pulse.PhysicalY);

            // Three staggered concentric rings.
            for (int i = 0; i < 3; i++)
            {
                double delay = i * 110.0;
                double localElapsed = elapsed - delay;
                double localDuration = pulse.DurationMs - delay;
                if (localElapsed <= 0 || localDuration <= 0) continue;

                double t = Math.Clamp(localElapsed / localDuration, 0.0, 1.0);
                double eased = 1.0 - Math.Pow(1.0 - t, 2.5);
                double radius = pulse.MaxRadius * (1.0 - eased * 0.88);
                double alpha = (1.0 - t) * 0.95;

                var pen = CreatePen(pulse.ColorHex, alpha, 4.0);
                dc.DrawEllipse(null, pen, center, radius, radius);
            }
        }
    }

    public static Geometry CreateShapeGeometry(Point center, HighlightShape shape, double radius)
    {
        Geometry g = shape switch
        {
            HighlightShape.RoundedRectangle => new RectangleGeometry(
                new Rect(center.X - (radius * 1.45), center.Y - (radius * 0.68), radius * 2.9, radius * 1.36),
                radius * 0.45,
                radius * 0.45),
            HighlightShape.Square => new RectangleGeometry(
                new Rect(center.X - radius, center.Y - radius, radius * 2.0, radius * 2.0),
                radius * 0.16,
                radius * 0.16),
            _ => new EllipseGeometry(center, radius, radius)
        };
        g.Freeze();
        return g;
    }

    private static Brush CreateBrush(string hex, double opacity)
    {
        var brush = new SolidColorBrush(ColorHelper.ToWpfColor(hex, opacity));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(string hex, double opacity, double thickness)
    {
        var pen = new Pen(CreateBrush(hex, opacity), Math.Max(0.5, thickness))
        {
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }
}
