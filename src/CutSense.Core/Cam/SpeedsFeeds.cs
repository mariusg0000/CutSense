// WHAT: Speeds and feeds formulas (utilities-tools.md): each function computes one of tooth loading,
// surface speed, feedrate and RPM from the others; null when a divisor is zero.
// HOW: Pure functions. Metric: diameter mm, feed mm/min, surface speed m/min. Imperial: diameter in,
// feed in/min, surface speed ft/min (the usual machinist unit).
using CutSense.Core.Model;

namespace CutSense.Core.Cam;

public sealed record SpeedsFeedsValues(int Flutes, double Diameter, double ToothLoading, double SurfaceSpeed, double Feedrate, double Rpm);

public static class SpeedsFeeds
{
    // Surface speed = RPM * pi * D / Divisor.
    private static double Divisor(Units units) => units == Units.Mm ? 1000 : 12;

    public static double? ToothLoading(double feedrate, double rpm, int flutes) =>
        rpm * flutes > 0 ? feedrate / (rpm * flutes) : null;

    public static double SurfaceSpeed(Units units, double rpm, double diameter) => rpm * Math.PI * diameter / Divisor(units);

    public static double Feedrate(double rpm, double toothLoading, int flutes) => rpm * toothLoading * flutes;

    public static double? RpmFromFeed(double feedrate, double toothLoading, int flutes) =>
        toothLoading * flutes > 0 ? feedrate / (toothLoading * flutes) : null;

    public static double? RpmFromSpeed(Units units, double surfaceSpeed, double diameter) =>
        diameter > 0 ? surfaceSpeed * Divisor(units) / (Math.PI * diameter) : null;

    /// <summary>Starting values: diameter, cut feedrate and spindle speed from the MOP, flutes and tooth load from the library tool.</summary>
    public static SpeedsFeedsValues Initial(MopContext ctx, ToolLibrary? library)
    {
        var tool = ctx.ResolveTool(library);
        return new SpeedsFeedsValues(tool.Entry?.Flutes ?? 0, tool.Diameter, tool.Entry?.ToothLoad ?? 0, 0,
            ctx.GetDouble(MopProp.CutFeedrate), ctx.GetDouble(MopProp.SpindleSpeed));
    }
}
