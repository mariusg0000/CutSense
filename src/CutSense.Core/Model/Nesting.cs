// WHAT: The Nesting composite of a Part (cam-nesting.md): how the Part's MOPs are repeated on the table.
// HOW: Plain settings only; Cam/NestPlacement.cs turns them into copy offsets and the gcode producer
// replicates the toolpaths. Items are the copy offsets of the Manual method.
using CutSense.Core.Geometry;

namespace CutSense.Core.Model;

public enum NestMethod { None, Grid, IsoGrid, Manual, PointList }

/// <summary>Direction of the layout: copies run in the first direction, then step in the second to the next line.</summary>
public enum GridOrder { RightUp, RightDown, LeftUp, LeftDown, UpRight, UpLeft, DownRight, DownLeft }

public enum NestGcodeOrder { Auto, NestEachMop, AllMopsPerCopy }

public sealed class Nesting
{
    public NestMethod Method { get; set; } = NestMethod.None;
    public int Rows { get; set; } = 1;
    public int Columns { get; set; } = 1;

    /// <summary>Gap between the outermost toolpaths of neighbouring copies.</summary>
    public double Spacing { get; set; }

    public GridOrder Order { get; set; } = GridOrder.RightUp;

    /// <summary>Reverses the first direction on every other line instead of a rapid back to the start.</summary>
    public bool Alternate { get; set; }

    public int PointListId { get; set; }
    public NestGcodeOrder GcodeOrder { get; set; } = NestGcodeOrder.Auto;

    /// <summary>Copy offsets of the Manual method, in machining order.</summary>
    public List<Point3> Items { get; } = new();
}
