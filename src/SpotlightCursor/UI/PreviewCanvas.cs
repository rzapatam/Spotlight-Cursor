using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SpotlightCursor.Models;
using SpotlightCursor.Overlay;
using SpotlightCursor.Services;

namespace SpotlightCursor.UI;

public sealed class PreviewCanvas : FrameworkElement
{
    private static readonly Brush SlideBgBrush = CreateFrozenGradient();
    private static readonly Brush SlideCardBrush = CreateFrozenBrush(Color.FromArgb(35, 255, 255, 255));
    private static readonly Brush SlideLineBrush = CreateFrozenBrush(Color.FromArgb(55, 255, 255, 255));
    private static readonly Brush SlideAccentBrush = CreateFrozenBrush(Color.FromArgb(95, 56, 189, 248));
    private static readonly Pen ArrowOutlinePen = CreateFrozenPen(Color.FromRgb(18, 22, 30), 1.4);

    private readonly OverlayState _previewState = new();
    private readonly DispatcherTimer _animTimer;
    private AppSettings _settings = new();
    private Point _cursorPos = new(140, 110);
    private bool _hasMoved;

    public PreviewCanvas()
    {
        ClipToBounds = true;
        Focusable = false;
        Cursor = Cursors.Arrow;

        _animTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _animTimer.Tick += (_, _) => InvalidateVisual();

        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible && _animTimer.IsEnabled)
            {
                _animTimer.Stop();
            }
        };
        Unloaded += (_, _) => _animTimer.Stop();

        MouseMove += OnPreviewMouseMove;
        MouseLeave += (_, _) =>
        {
            _hasMoved = false;
            InvalidateVisual();
        };
        MouseLeftButtonDown += (_, e) =>
        {
            Point p = e.GetPosition(this);
            _previewState.AddClickRipple((int)p.X, (int)p.Y, MouseButtonKind.Left, _settings, Environment.TickCount64);
            EnsureTimer();
            InvalidateVisual();
        };
        MouseRightButtonDown += (_, e) =>
        {
            Point p = e.GetPosition(this);
            _previewState.AddClickRipple((int)p.X, (int)p.Y, MouseButtonKind.Right, _settings, Environment.TickCount64);
            EnsureTimer();
            InvalidateVisual();
            e.Handled = true;
        };
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings.Clone();
        InvalidateVisual();
    }

    public void TriggerSamplePulse()
    {
        Point center = _hasMoved ? _cursorPos : new Point(ActualWidth / 2.0, ActualHeight / 2.0);
        _previewState.AddAttentionPulse((int)center.X, (int)center.Y, _settings, Environment.TickCount64);
        EnsureTimer();
        InvalidateVisual();
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        _cursorPos = e.GetPosition(this);
        _hasMoved = true;
        InvalidateVisual();
    }

    private void EnsureTimer()
    {
        if (!_animTimer.IsEnabled)
        {
            _animTimer.Start();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        var rect = new Rect(0, 0, w, h);

        // Simulated presentation slide background so spotlight, halo, and ring contrast clearly.
        dc.DrawRoundedRectangle(SlideBgBrush, null, rect, 10, 10);

        DrawSampleSlideElements(dc, w, h);

        long now = Environment.TickCount64;
        bool stillAnimating = _previewState.PruneExpired(now);
        if (!stillAnimating && _animTimer.IsEnabled)
        {
            _animTimer.Stop();
        }

        Point cursor = _hasMoved ? _cursorPos : new Point(w * 0.52, h * 0.50);
        double magDiameter = Math.Min(_settings.MagnifierDiameterPx * 0.55, Math.Min(w, h) * 0.58);

        OverlayRenderer.Render(
            dc,
            rect,
            cursor,
            true,
            _settings,
            _previewState,
            now,
            (px, py) => new Point(px, py),
            _settings.MagnifierEnabled,
            magDiameter);

        // Draw a crisp sample pointer arrow at the preview cursor position.
        DrawSampleArrow(dc, cursor);
    }

    private static void DrawSampleSlideElements(DrawingContext dc, double w, double h)
    {
        dc.DrawRoundedRectangle(SlideCardBrush, null, new Rect(18, 18, w - 36, 32), 6, 6);
        dc.DrawRoundedRectangle(SlideAccentBrush, null, new Rect(28, 28, 86, 12), 4, 4);
        dc.DrawRoundedRectangle(SlideLineBrush, null, new Rect(24, 68, w * 0.55, 10), 4, 4);
        dc.DrawRoundedRectangle(SlideLineBrush, null, new Rect(24, 88, w * 0.40, 10), 4, 4);

        // Mini chart bars at bottom
        double baseY = h - 22;
        double[] heights = { 28, 46, 36, 60, 42 };
        for (int i = 0; i < heights.Length; i++)
        {
            double x = 26 + i * 30;
            if (x + 18 > w - 20) break;
            dc.DrawRoundedRectangle(SlideAccentBrush, null, new Rect(x, baseY - heights[i], 18, heights[i]), 3, 3);
        }
    }

    private static void DrawSampleArrow(DrawingContext dc, Point p)
    {
        Point[] pts = PointerGeometry.CreateWpfArrow(p.X, p.Y, 0.80);
        var geom = new StreamGeometry();
        using (StreamGeometryContext ctx = geom.Open())
        {
            ctx.BeginFigure(pts[0], true, true);
            for (int i = 1; i < pts.Length; i++)
            {
                ctx.LineTo(pts[i], true, true);
            }
        }
        geom.Freeze();

        dc.DrawGeometry(Brushes.White, ArrowOutlinePen, geom);
    }

    private static Brush CreateFrozenGradient()
    {
        var bg = new LinearGradientBrush(Color.FromRgb(26, 32, 46), Color.FromRgb(18, 22, 33), 45);
        bg.Freeze();
        return bg;
    }

    private static Brush CreateFrozenBrush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen CreateFrozenPen(Color c, double thickness)
    {
        var p = new Pen(CreateFrozenBrush(c), thickness);
        p.Freeze();
        return p;
    }
}
