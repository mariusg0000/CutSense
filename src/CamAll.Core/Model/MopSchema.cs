// WHAT: Names, defaults and applicability of the MOP properties kept in a MOP's PropertySet
// (cam-operations-common.md, cam-operations-2d.md matrix). Type-specific properties are added by
// the generator that needs them.
// HOW: A property that does not apply to a MOP type is neither shown nor resolved. Defaults are the
// value when neither the MOP nor any style says otherwise; the spec gives no numbers for most of
// them, so they are proposals in millimetres (the shipped inch library overrides them). Option
// values are stored as the enum name of the value.
namespace CamAll.Core.Model;

public static class MopProp
{
    public const string ClearancePlane = nameof(ClearancePlane);
    public const string StockSurface = nameof(StockSurface);
    public const string TargetDepth = nameof(TargetDepth);
    public const string WorkPlane = nameof(WorkPlane);
    public const string DepthIncrement = nameof(DepthIncrement);
    public const string FinalDepthIncrement = nameof(FinalDepthIncrement);
    public const string CutFeedrate = nameof(CutFeedrate);
    public const string PlungeFeedrate = nameof(PlungeFeedrate);
    public const string StepoverFeedrate = nameof(StepoverFeedrate);
    public const string StepOver = nameof(StepOver);
    public const string CutOrdering = nameof(CutOrdering);
    public const string CutWidth = nameof(CutWidth);
    public const string InsideOutside = nameof(InsideOutside);
    public const string CornerOvercut = nameof(CornerOvercut);
    public const string MillingDirection = nameof(MillingDirection);
    public const string CollisionDetection = nameof(CollisionDetection);
    public const string MaxCrossoverDistance = nameof(MaxCrossoverDistance);
    public const string RoughingClearance = nameof(RoughingClearance);
    public const string OptimisationMode = nameof(OptimisationMode);
    public const string VelocityMode = nameof(VelocityMode);
    public const string SpindleDirection = nameof(SpindleDirection);
    public const string SpindleSpeed = nameof(SpindleSpeed);
    public const string SpindleRange = nameof(SpindleRange);
    public const string ToolNumber = nameof(ToolNumber);
    public const string ToolDiameter = nameof(ToolDiameter);
    public const string ToolProfile = nameof(ToolProfile);
    public const string LeadInType = nameof(LeadInType);
    public const string LeadInSpiralAngle = nameof(LeadInSpiralAngle);
    public const string LeadInTangentRadius = nameof(LeadInTangentRadius);
    public const string LeadInFeedrate = nameof(LeadInFeedrate);
    public const string LeadOutType = nameof(LeadOutType);
    public const string LeadOutSpiralAngle = nameof(LeadOutSpiralAngle);
    public const string LeadOutTangentRadius = nameof(LeadOutTangentRadius);
    public const string LeadOutFeedrate = nameof(LeadOutFeedrate);
    public const string TabMethod = nameof(TabMethod);
    public const string TabDistance = nameof(TabDistance);
    public const string TabMinimum = nameof(TabMinimum);
    public const string TabMaximum = nameof(TabMaximum);
    public const string TabSizeThreshold = nameof(TabSizeThreshold);
    public const string TabHeight = nameof(TabHeight);
    public const string TabWidth = nameof(TabWidth);
    public const string TabStyle = nameof(TabStyle);
    public const string TabUseLeadIns = nameof(TabUseLeadIns);
    public const string FinishStepover = nameof(FinishStepover);
    public const string FinishStepoverAtTargetDepth = nameof(FinishStepoverAtTargetDepth);
    public const string RegionFillStyle = nameof(RegionFillStyle);
    public const string DrillingMethod = nameof(DrillingMethod);
    public const string HoleDiameter = nameof(HoleDiameter);
    public const string PeckDistance = nameof(PeckDistance);
    public const string RetractHeight = nameof(RetractHeight);
    public const string Dwell = nameof(Dwell);
    public const string SpiralFlatBase = nameof(SpiralFlatBase);
    public const string DrillLeadOut = nameof(DrillLeadOut);
    public const string DrillLeadOutLength = nameof(DrillLeadOutLength);
    public const string CustomScript = nameof(CustomScript);
    public const string ToolVeeAngle = nameof(ToolVeeAngle);
    public const string Tolerance = nameof(Tolerance);
    public const string VCarveMode = nameof(VCarveMode);
    public const string FlatBottomClearing = nameof(FlatBottomClearing);
    public const string FlatClearingStepOver = nameof(FlatClearingStepOver);
    public const string InlayMode = nameof(InlayMode);
    public const string InlayMargin = nameof(InlayMargin);
    public const string InlayGap = nameof(InlayGap);
    public const string Profile3DMethod = nameof(Profile3DMethod);
    public const string Resolution = nameof(Resolution);
    public const string StartCorner = nameof(StartCorner);
    public const string ScanlineGradientThreshold = nameof(ScanlineGradientThreshold);
    public const string RoughingFinishing = nameof(RoughingFinishing);
    public const string BoundaryMethod = nameof(BoundaryMethod);
    public const string BoundaryMargin = nameof(BoundaryMargin);
    public const string Mold = nameof(Mold);
    public const string BackFace = nameof(BackFace);
    public const string BackFaceZeroZ = nameof(BackFaceZeroZ);
    public const string FlipAxis = nameof(FlipAxis);
    public const string ClipMinX = nameof(ClipMinX);
    public const string ClipMinY = nameof(ClipMinY);
    public const string ClipMaxX = nameof(ClipMaxX);
    public const string ClipMaxY = nameof(ClipMaxY);
    public const string SideProfileMethod = nameof(SideProfileMethod);
    public const string SideProfileValue = nameof(SideProfileValue);
    public const string AdjustCutWidth = nameof(AdjustCutWidth);
    public const string SourceFile = nameof(SourceFile);
    public const string ArcCenterMode = nameof(ArcCenterMode);
    public const string DistanceMode = nameof(DistanceMode);
    public const string LatheCutDirection = nameof(LatheCutDirection);
    public const string LatheLeadInLength = nameof(LatheLeadInLength);
    public const string LatheLeadOutLength = nameof(LatheLeadOutLength);
    public const string CustomMopHeader = nameof(CustomMopHeader);
    public const string CustomMopFooter = nameof(CustomMopFooter);
}

[Flags]
public enum MopTypes
{
    Profile = 1, Pocket = 2, Drill = 4, Engrave = 8, VCarve = 16, Profile3D = 32, NcFile = 64, Lathe = 128,
    All = Profile | Pocket | Drill | Engrave | VCarve | Profile3D | NcFile | Lathe,
}

public sealed record PropDef(string Name, object Default, MopTypes Types);

public static class MopSchema
{
    private const MopTypes P = MopTypes.Profile, K = MopTypes.Pocket, D = MopTypes.Drill, E = MopTypes.Engrave, V = MopTypes.VCarve, S = MopTypes.Profile3D, N = MopTypes.NcFile, L = MopTypes.Lathe;

    public static readonly IReadOnlyList<PropDef> All = new PropDef[]
    {
        new(MopProp.ClearancePlane, 5.0, MopTypes.All),
        new(MopProp.StockSurface, 0.0, MopTypes.All),
        new(MopProp.TargetDepth, 0.0, MopTypes.All),
        new(MopProp.WorkPlane, "XY", MopTypes.All),
        new(MopProp.DepthIncrement, 0.0, MopTypes.All),
        new(MopProp.FinalDepthIncrement, 0.0, P | K | E),
        new(MopProp.CutFeedrate, 400.0, MopTypes.All),
        new(MopProp.PlungeFeedrate, 200.0, MopTypes.All),
        new(MopProp.StepoverFeedrate, 400.0, P | K | V | S),
        new(MopProp.StepOver, 0.4, P | K | S),
        new(MopProp.CutOrdering, "DepthFirst", P | K),
        new(MopProp.CutWidth, 0.0, P),
        new(MopProp.InsideOutside, "Outside", P),
        new(MopProp.CornerOvercut, false, P),
        new(MopProp.MillingDirection, "Climb", P | K),
        new(MopProp.CollisionDetection, false, P | K),
        new(MopProp.MaxCrossoverDistance, 0.2, MopTypes.All),
        new(MopProp.RoughingClearance, 0.0, P | K | D | E | S | L),
        new(MopProp.OptimisationMode, "New", MopTypes.All),
        new(MopProp.VelocityMode, "Default", MopTypes.All),
        new(MopProp.SpindleDirection, "CW", MopTypes.All),
        new(MopProp.SpindleSpeed, 0.0, MopTypes.All),
        new(MopProp.SpindleRange, 0.0, MopTypes.All),
        new(MopProp.ToolNumber, 0.0, MopTypes.All),
        new(MopProp.ToolDiameter, 0.0, MopTypes.All),
        new(MopProp.ToolProfile, "Unspecified", MopTypes.All),
        new(MopProp.LeadInType, "None", P | K),
        new(MopProp.LeadInSpiralAngle, 0.0, P | K),
        new(MopProp.LeadInTangentRadius, 2.0, P | K),
        new(MopProp.LeadInFeedrate, 0.0, P | K),
        new(MopProp.LeadOutType, "None", P | K),
        new(MopProp.LeadOutSpiralAngle, 0.0, P | K),
        new(MopProp.LeadOutTangentRadius, 2.0, P | K),
        new(MopProp.LeadOutFeedrate, 0.0, P | K),
        new(MopProp.TabMethod, "None", P),
        new(MopProp.TabDistance, 30.0, P),
        new(MopProp.TabMinimum, 2.0, P),
        new(MopProp.TabMaximum, 8.0, P),
        new(MopProp.TabSizeThreshold, 0.0, P),
        new(MopProp.TabHeight, 2.0, P),
        new(MopProp.TabWidth, 4.0, P),
        new(MopProp.TabStyle, "Square", P),
        new(MopProp.TabUseLeadIns, false, P),
        new(MopProp.FinishStepover, 0.0, K),
        new(MopProp.FinishStepoverAtTargetDepth, false, K),
        new(MopProp.RegionFillStyle, "OutsideOffsets", K | S),
        new(MopProp.DrillingMethod, "CannedCycle", D),
        new(MopProp.HoleDiameter, 0.0, D),
        new(MopProp.PeckDistance, 0.0, D),
        new(MopProp.RetractHeight, 1.0, D),
        new(MopProp.Dwell, 0.0, D),
        new(MopProp.SpiralFlatBase, true, D),
        new(MopProp.DrillLeadOut, false, D),
        new(MopProp.DrillLeadOutLength, 0.0, D),
        new(MopProp.CustomScript, "", D),
        new(MopProp.ToolVeeAngle, 0.0, V),
        new(MopProp.Tolerance, 0.01, V),
        new(MopProp.VCarveMode, "Simple", V),
        new(MopProp.FlatBottomClearing, "None", V),
        new(MopProp.FlatClearingStepOver, 0.4, V),
        new(MopProp.InlayMode, "None", V),
        new(MopProp.InlayMargin, 5.0, V),
        new(MopProp.InlayGap, 0.1, V),
        new(MopProp.Profile3DMethod, "WaterlineRough", S),
        new(MopProp.Resolution, 0.25, S),
        new(MopProp.StartCorner, "LowerLeft", S),
        new(MopProp.ScanlineGradientThreshold, 90.0, S),
        new(MopProp.RoughingFinishing, "Roughing", S | L),
        new(MopProp.BoundaryMethod, "BoundingBox", S),
        new(MopProp.BoundaryMargin, 0.0, S),
        new(MopProp.Mold, false, S),
        new(MopProp.BackFace, false, S),
        new(MopProp.BackFaceZeroZ, 0.0, S),
        new(MopProp.FlipAxis, "X", S),
        new(MopProp.ClipMinX, 0.0, S),
        new(MopProp.ClipMinY, 0.0, S),
        new(MopProp.ClipMaxX, 0.0, S),
        new(MopProp.ClipMaxY, 0.0, S),
        new(MopProp.SideProfileMethod, "None", P),
        new(MopProp.SideProfileValue, 0.0, P),
        new(MopProp.AdjustCutWidth, false, P),
        new(MopProp.SourceFile, "", N),
        new(MopProp.ArcCenterMode, "Relative", N),
        new(MopProp.DistanceMode, "Absolute", N),
        new(MopProp.LatheCutDirection, "RightHand", L),
        new(MopProp.LatheLeadInLength, 0.0, L),
        new(MopProp.LatheLeadOutLength, 0.0, L),
        new(MopProp.CustomMopHeader, "", MopTypes.All),
        new(MopProp.CustomMopFooter, "", MopTypes.All),
    };

    private static readonly Dictionary<string, PropDef> ByName = All.ToDictionary(d => d.Name);

    public static PropDef? Find(string name) => ByName.GetValueOrDefault(name);

    public static MopTypes Flag(MopType type) => type switch
    {
        MopType.Profile => P, MopType.Pocket => K, MopType.Drill => D, MopType.Engrave => E, MopType.VCarve => V, MopType.Profile3D => S, MopType.NcFile => N, _ => L,
    };

    public static IEnumerable<PropDef> For(MopType type) => All.Where(d => (d.Types & Flag(type)) != 0);

    public static bool Applies(MopType type, string name) => Find(name) is { } d && (d.Types & Flag(type)) != 0;
}
