using SpotlightCursor.Models;
using SpotlightCursor.Overlay;
using Xunit;

namespace SpotlightCursor.Tests;

public class OverlayStateTests
{
    [Fact]
    public void RipplesAndPulses_ExpireDeterministically()
    {
        var settings = new AppSettings { ClickRippleDurationMs = 400, EnableClickRipples = true };
        var state = new OverlayState();

        state.AddClickRipple(100, 200, MouseButtonKind.Left, settings, 1000);
        state.AddAttentionPulse(100, 200, settings, 1000);

        Assert.True(state.PruneExpired(1200));
        Assert.Single(state.Ripples);
        Assert.Single(state.Pulses);

        Assert.True(state.PruneExpired(1500));
        Assert.Empty(state.Ripples);
        Assert.Single(state.Pulses);

        Assert.False(state.PruneExpired(2000));
        Assert.Empty(state.Pulses);
    }
}
