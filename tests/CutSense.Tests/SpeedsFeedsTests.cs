// WHAT: Tests of the speeds and feeds formulas against the acceptance numbers of utilities-tools.md.
// HOW: Direct calls of the pure functions.
using CutSense.Core.Cam;
using CutSense.Core.Model;
using Xunit;

namespace CutSense.Tests;

public class SpeedsFeedsTests
{
    [Fact]
    public void Metric_acceptance_sequence()
    {
        var rpm = SpeedsFeeds.RpmFromSpeed(Units.Mm, 150, 6)!.Value;
        Assert.Equal(7957.7, rpm, 1);
        Assert.Equal(238.73, SpeedsFeeds.Feedrate(rpm, 0.01, 3), 1);
        Assert.Equal(300, SpeedsFeeds.Feedrate(10000, 0.01, 3), 6);
        Assert.Equal(188.5, SpeedsFeeds.SurfaceSpeed(Units.Mm, 10000, 6), 1);
        Assert.Equal(3183.1, SpeedsFeeds.Feedrate(rpm, 0.1, 4), 1);
        Assert.Equal(5000, SpeedsFeeds.RpmFromFeed(2000, 0.1, 4)!.Value, 6);
        Assert.Equal(94.25, SpeedsFeeds.SurfaceSpeed(Units.Mm, 5000, 6), 2);
        Assert.Equal(0.0628, SpeedsFeeds.ToothLoading(2000, 7958, 4)!.Value, 4);
    }

    [Fact]
    public void Imperial_surface_speed_is_feet_per_minute()
    {
        Assert.Equal(Math.PI * 1000 * 0.5 / 12, SpeedsFeeds.SurfaceSpeed(Units.Inch, 1000, 0.5), 9);
        Assert.Equal(1000, SpeedsFeeds.RpmFromSpeed(Units.Inch, Math.PI * 1000 * 0.5 / 12, 0.5)!.Value, 9);
    }

    [Fact]
    public void Zero_divisors_give_null()
    {
        Assert.Null(SpeedsFeeds.ToothLoading(100, 0, 2));
        Assert.Null(SpeedsFeeds.RpmFromFeed(100, 0, 2));
        Assert.Null(SpeedsFeeds.RpmFromSpeed(Units.Mm, 100, 0));
    }
}
