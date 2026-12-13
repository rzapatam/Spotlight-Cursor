using System.Drawing;
using WpfPoint = System.Windows.Point;

namespace SpotlightCursor.Services;

internal static class PointerGeometry
{
    // Normalized 7-point arrow polygon relative to tip (0, 0) at 1x unit scale (~20 px tall).
    private static readonly (float X, float Y)[] UnitArrowOffsets =
    {
        (0f, 0f),
        (0f, 20f),
        (4.8f, 15.5f),
        (8.6f, 23f),
        (12f, 21.3f),
        (8.2f, 13.8f),
        (14.5f, 13.8f)
    };

    public static PointF[] CreateDrawingArrow(float originX, float originY, float scale)
    {
        var pts = new PointF[UnitArrowOffsets.Length];
        for (int i = 0; i < UnitArrowOffsets.Length; i++)
        {
            pts[i] = new PointF(
                originX + UnitArrowOffsets[i].X * scale,
                originY + UnitArrowOffsets[i].Y * scale);
        }
        return pts;
    }

    public static WpfPoint[] CreateWpfArrow(double originX, double originY, double scale = 1.0)
    {
        var pts = new WpfPoint[UnitArrowOffsets.Length];
        for (int i = 0; i < UnitArrowOffsets.Length; i++)
        {
            pts[i] = new WpfPoint(
                originX + UnitArrowOffsets[i].X * scale,
                originY + UnitArrowOffsets[i].Y * scale);
        }
        return pts;
    }
}
