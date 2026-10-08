// WHAT: The machining side of the document: the Machining folder, its Parts and their MOPs
// (cam-operations-common.md, gcode-output.md), plus the Stock block of material.
// HOW: Machining and Part hold the defaults the spec lists for them as plain typed fields; blank,
// 0, Unspecified or an undefined Stock mean "not set here, use the level above". A MOP keeps its
// style name, source entity IDs and start point as fields and every other property in a
// PropertySet (Default / Auto / Value). Gcode options of the Machining folder join with the post processor.
using CamAll.Core.Geometry;

namespace CamAll.Core.Model;

public sealed class Stock
{
    public string Material { get; set; } = "";
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }

    /// <summary>Z of the top of the stock.</summary>
    public double Surface { get; set; }

    public double SizeX { get; set; }
    public double SizeY { get; set; }
    public double SizeZ { get; set; }
    public Rgb Color { get; set; } = new(180, 140, 90);

    /// <summary>Undefined when all three sizes are 0.</summary>
    public bool IsDefined => SizeX != 0 || SizeY != 0 || SizeZ != 0;
}

public enum MopType { Profile, Pocket, Drill, Engrave, VCarve, Profile3D, NcFile, Lathe }

/// <summary>How I and J of an arc are written (gcode-output.md): Default defers to the post processor.</summary>
public enum ArcCenterMode { Default, Absolute, IncrementalCP1, IncrementalP1C, IncrementalCP2, IncrementalP2C }

public enum RebuildMode { Always, Prompt, IfNeeded }

public sealed class Mop
{
    public Mop(MopType type, string name)
    {
        Type = type;
        Name = name;
    }

    public MopType Type { get; }

    /// <summary>Stable ID, assigned by <see cref="Machining.Register(Mop)"/>; kept by rename, move and undo, never reused.</summary>
    public int Id { get; set; }
    public string Name { get; set; }
    public bool Enabled { get; set; } = true;

    /// <summary>IDs of the source entities.</summary>
    public List<int> PrimitiveIds { get; } = new();

    /// <summary>IDs of source groups; members are resolved at generation, so membership changes are followed.</summary>
    public List<int> GroupIds { get; } = new();

    public string Style { get; set; } = "";
    public string Tag { get; set; } = "";

    /// <summary>Requested start of the operation; null means not set.</summary>
    public Point3? StartPoint { get; set; }

    /// <summary>Holding tab positions on the source shapes; used by Tab Method Manual.</summary>
    public List<Point3> TabPoints { get; } = new();

    public PropertySet Properties { get; set; } = new();
    public System.Text.Json.Nodes.JsonObject Extra { get; set; } = new();

    /// <summary>Source IDs that no longer exist in the drawing; the next generation warns about them.</summary>
    public List<int> MissingSources(Drawing d) => PrimitiveIds.Where(id => d.FindEntity(id) is null).ToList();

    /// <summary>Group IDs that no longer exist (or have no members) in the drawing.</summary>
    public List<int> MissingGroups(Drawing d) => GroupIds.Where(id => d.FindGroup(id) is not { } g || !d.GroupMembers(g).Any()).ToList();

    /// <summary>Source entity IDs: the Primitive IDs, then the members of the source groups; no duplicates.</summary>
    public List<int> SourceIds(Drawing d) => PrimitiveIds
        .Concat(GroupIds.Select(d.FindGroup).OfType<EntityGroup>().SelectMany(g => d.GroupMembers(g).Select(e => e.Id)))
        .Distinct().ToList();

    /// <summary>Reset to defaults: every property goes back to the Default state.</summary>
    public void ResetToDefaults() => Properties = new PropertySet();
}

public sealed class Part
{
    public Part(string name) => Name = name;

    /// <summary>Stable ID, assigned by <see cref="Machining.Register(Part)"/>; kept by rename and undo, never reused.</summary>
    public int Id { get; set; }
    public string Name { get; set; }
    public bool Enabled { get; set; } = true;
    public string Tag { get; set; } = "";
    public string OutFile { get; set; } = "";

    /// <summary>Drawing point used as X=0, Y=0 in the gcode; null uses the Machining one.</summary>
    public Point3? MachiningOrigin { get; set; }

    public Stock Stock { get; set; } = new();
    public Nesting Nesting { get; set; } = new();
    public string Style { get; set; } = "";
    public string StyleLibrary { get; set; } = "";
    public string ToolLibrary { get; set; } = "";
    public int ToolNumber { get; set; }
    public double ToolDiameter { get; set; }
    public ToolProfile ToolProfile { get; set; } = ToolProfile.Unspecified;
    public List<Mop> Mops { get; } = new();
    public System.Text.Json.Nodes.JsonObject Extra { get; set; } = new();
}

public sealed class Machining
{
    public Point3 MachiningOrigin { get; set; } = Point3.Origin;
    public Stock Stock { get; set; } = new();
    public string Style { get; set; } = "";
    public string StyleLibrary { get; set; } = "";
    public string ToolLibrary { get; set; } = "";
    public int ToolNumber { get; set; }
    public double ToolDiameter { get; set; }
    public ToolProfile ToolProfile { get; set; } = ToolProfile.Unspecified;
    public List<Part> Parts { get; } = new();

    // Gcode options (gcode-output.md, "Machining folder properties").
    public string OutFile { get; set; } = "";

    /// <summary>Name of the post processor; blank uses the default one.</summary>
    public string PostProcessor { get; set; } = "";

    /// <summary>One `$macro=value` per line, handed to the post processor.</summary>
    public string PostProcessorMacros { get; set; } = "";

    public string CustomFileHeader { get; set; } = "";
    public string CustomFileFooter { get; set; } = "";
    public ArcCenterMode ArcCenterMode { get; set; } = ArcCenterMode.Default;

    /// <summary>Height above the cut level where a rapid plunge turns into a feed plunge; 0 = feed all the way; -1 = one minor grid unit.</summary>
    public double FastPlungeHeight { get; set; } = -1;

    /// <summary>Default, ConstantVelocity or ExactStop.</summary>
    public string VelocityMode { get; set; } = "Default";

    /// <summary>Number pattern; blank uses the post processor's.</summary>
    public string NumberFormat { get; set; } = "";

    public double InnerTabScale { get; set; } = 1;
    public double OuterTabScale { get; set; } = 1;
    public RebuildMode RebuildToolpathBeforePost { get; set; } = RebuildMode.Always;

    /// <summary>The Part that receives new MOPs.</summary>
    public Part? ActivePart { get; set; }

    public System.Text.Json.Nodes.JsonObject Extra { get; set; } = new();

    /// <summary>Highest Part ID ever assigned; saved so IDs are not reused after a reload.</summary>
    public int LastPartId { get; set; }

    /// <summary>Highest MOP ID ever assigned; saved so IDs are not reused after a reload.</summary>
    public int LastMopId { get; set; }

    /// <summary>Gives the Part and its MOPs an ID where they have none (existing IDs are kept).</summary>
    public void Register(Part part)
    {
        if (part.Id == 0) part.Id = ++LastPartId;
        else LastPartId = Math.Max(LastPartId, part.Id);
        foreach (var mop in part.Mops) Register(mop);
    }

    public void Register(Mop mop)
    {
        if (mop.Id == 0) mop.Id = ++LastMopId;
        else LastMopId = Math.Max(LastMopId, mop.Id);
    }

    public Part AddPart(string? name = null)
    {
        var part = new Part(name ?? $"Part{Parts.Count + 1}");
        Register(part);
        Parts.Add(part);
        ActivePart = part;
        return part;
    }

    public IEnumerable<Mop> AllMops => Parts.SelectMany(p => p.Mops);

    /// <summary>Adds a MOP to the active Part, creating a Part if there is none.</summary>
    public Mop AddMop(MopType type, IEnumerable<int> primitiveIds)
    {
        var part = ActivePart ?? AddPart();
        var n = AllMops.Count(m => m.Type == type) + 1;
        var mop = new Mop(type, $"{type}{n}");
        mop.PrimitiveIds.AddRange(primitiveIds);
        Register(mop);
        part.Mops.Add(mop);
        return mop;
    }

    public Part? PartOf(Mop mop) => Parts.FirstOrDefault(p => p.Mops.Contains(mop));
}
