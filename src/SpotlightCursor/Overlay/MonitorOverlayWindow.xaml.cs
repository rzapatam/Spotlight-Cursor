using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SpotlightCursor.Models;
using SpotlightCursor.Native;

namespace SpotlightCursor.Overlay;

public partial class MonitorOverlayWindow : Window
{
    private readonly OverlaySurface _surface = new();
    private IntPtr _hwnd;

    public MonitorDescriptor Monitor { get; }
    public IntPtr Handle => _hwnd;

    public MonitorOverlayWindow(MonitorDescriptor monitor)
    {
        Monitor = monitor;
        InitializeComponent();
        RootGrid.Children.Add(_surface);

        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        WindowStyleHelper.MakeClickThroughOverlay(_hwnd);
        WindowStyleHelper.PositionTopMost(_hwnd, Monitor.Left, Monitor.Top, Monitor.Width, Monitor.Height);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (_hwnd != IntPtr.Zero)
        {
            WindowStyleHelper.PositionTopMost(_hwnd, Monitor.Left, Monitor.Top, Monitor.Width, Monitor.Height);
        }
    }

    public void ReassertTopMost()
    {
        if (_hwnd != IntPtr.Zero)
        {
            WindowStyleHelper.ReassertTopMost(_hwnd);
        }
    }

    public void RenderFrame(
        int physicalX,
        int physicalY,
        AppSettings settings,
        OverlayState state,
        long nowTickMs,
        bool magnifierActive)
    {
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : Monitor.ScaleX;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : Monitor.ScaleY;

        Point MapToDip(int px, int py) => new(
            (px - Monitor.Left) / scaleX,
            (py - Monitor.Top) / scaleY);

        Point cursorDip = MapToDip(physicalX, physicalY);
        bool cursorInMonitor = Monitor.ContainsPhysicalPoint(physicalX, physicalY);
        var viewport = new Rect(0, 0, Monitor.Width / scaleX, Monitor.Height / scaleY);
        double magDiameterDip = settings.MagnifierDiameterPx / scaleX;

        _surface.Update(dc => OverlayRenderer.Render(
            dc,
            viewport,
            cursorDip,
            cursorInMonitor,
            settings,
            state,
            nowTickMs,
            MapToDip,
            magnifierActive,
            magDiameterDip));
    }

    private sealed class OverlaySurface : FrameworkElement
    {
        private readonly DrawingVisual _visual = new();

        public OverlaySurface()
        {
            IsHitTestVisible = false;
            AddVisualChild(_visual);
        }

        protected override int VisualChildrenCount => 1;
        protected override Visual GetVisualChild(int index) => _visual;

        public void Update(Action<DrawingContext> drawAction)
        {
            using DrawingContext dc = _visual.RenderOpen();
            drawAction(dc);
        }
    }
}
