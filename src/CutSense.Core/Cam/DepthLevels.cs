// WHAT: The Z levels of the depth passes of a MOP (cam-operations-common.md, "depth and planes").
// HOW: Levels run from the first cut down to the Target Depth. With a Final Depth Increment the last
// pass is that deep: regular levels stop above Target + Final increment, then that level and the
// target follow. Target Depth above the Stock Surface is clamped to it with a warning.
namespace CutSense.Core.Cam;

public static class DepthLevels
{
    private const double Eps = 1e-9;

    public static List<double> Compute(double stockSurface, double targetDepth, double depthIncrement,
        double finalDepthIncrement, ICollection<string>? warnings = null)
    {
        if (targetDepth > stockSurface)
        {
            warnings?.Add($"Target Depth {targetDepth} is above the Stock Surface {stockSurface}; clamped to the Stock Surface.");
            targetDepth = stockSurface;
        }
        var levels = new List<double>();
        var depth = stockSurface - targetDepth;
        if (depthIncrement > 0 && depth > 0)
        {
            var finalStart = finalDepthIncrement > 0 && finalDepthIncrement < depth ? targetDepth + finalDepthIncrement : targetDepth;
            for (var k = 1; stockSurface - k * depthIncrement > finalStart + Eps; k++)
                levels.Add(stockSurface - k * depthIncrement);
            if (finalStart > targetDepth) levels.Add(finalStart);
        }
        levels.Add(targetDepth);
        return levels;
    }
}
