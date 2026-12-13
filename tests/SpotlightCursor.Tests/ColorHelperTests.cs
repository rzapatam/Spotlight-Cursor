using System.Windows.Media;
using SpotlightCursor.Services;
using Xunit;

namespace SpotlightCursor.Tests;

public class ColorHelperTests
{
    [Theory]
    [InlineData("#ffd500", "#FFD500")]
    [InlineData("00d4ff", "#00D4FF")]
    [InlineData("#80112233", "#112233")]
    [InlineData("invalid", "#FFD500")]
    [InlineData(null, "#FFD500")]
    public void NormalizeHex_HandlesValidAndInvalidInputs(string? input, string expected)
    {
        Assert.Equal(expected, ColorHelper.NormalizeHex(input, "#FFD500"));
    }

    [Fact]
    public void ToWpfColor_And_ToDrawingColor_ClampOpacityAndConvert()
    {
        Color wpf = ColorHelper.ToWpfColor("#FF00AA", 1.5);
        Assert.Equal(255, wpf.A);
        Assert.Equal(255, wpf.R);
        Assert.Equal(0, wpf.G);
        Assert.Equal(170, wpf.B);

        var drawing = ColorHelper.ToDrawingColor("#FF00AA", 1.5);
        Assert.Equal(255, drawing.A);
        Assert.Equal(255, drawing.R);
        Assert.Equal(0, drawing.G);
        Assert.Equal(170, drawing.B);
    }
}
