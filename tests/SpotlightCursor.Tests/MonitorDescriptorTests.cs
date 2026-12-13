using SpotlightCursor.Native;
using Xunit;

namespace SpotlightCursor.Tests;

public class MonitorDescriptorTests
{
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1919, 1079, true)]
    [InlineData(1920, 0, false)]
    [InlineData(0, 1080, false)]
    [InlineData(-1, 500, false)]
    public void ContainsPhysicalPoint_PrimaryMonitorBounds(int x, int y, bool expected)
    {
        var primary = new MonitorDescriptor("DISPLAY1", 0, 0, 1920, 1080, 96, 96, IsPrimary: true);
        Assert.Equal(expected, primary.ContainsPhysicalPoint(x, y));
    }

    [Theory]
    [InlineData(-1920, -200, true)]
    [InlineData(-1, 879, true)]
    [InlineData(0, 0, false)]
    [InlineData(-1921, 0, false)]
    public void ContainsPhysicalPoint_NegativeSecondaryMonitorBounds(int x, int y, bool expected)
    {
        var leftMonitor = new MonitorDescriptor("DISPLAY2", -1920, -200, 1920, 1080, 144, 144, IsPrimary: false);
        Assert.Equal(expected, leftMonitor.ContainsPhysicalPoint(x, y));
    }
}
