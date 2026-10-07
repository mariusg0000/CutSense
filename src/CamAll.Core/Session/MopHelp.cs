// WHAT: Help texts of the MOP properties, shown in the property grid's help panel (every property of
// every object has one, ui-workspace.md Drawing tab).
// HOW: One short sentence per property name of MopSchema; unknown names get an empty text.
using CamAll.Core.Model;

namespace CamAll.Core.Session;

public static class MopHelp
{
    private static readonly Dictionary<string, string> Texts = new()
    {
        [MopProp.ClearancePlane] = "Z height the tool retracts to for rapid moves between cuts.",
        [MopProp.StockSurface] = "Z of the top of the material; cutting depth levels start here.",
        [MopProp.TargetDepth] = "Z of the final cutting depth (negative into the stock).",
        [MopProp.WorkPlane] = "Plane the toolpath is cut in; selects G17, G18 or G19.",
        [MopProp.DepthIncrement] = "Depth of each cutting pass; 0 cuts to the target depth in one pass.",
        [MopProp.FinalDepthIncrement] = "Depth of the last pass; 0 uses the normal increment.",
        [MopProp.CutFeedrate] = "Feed rate of cutting moves, in drawing units per minute.",
        [MopProp.PlungeFeedrate] = "Feed rate of moves into the material.",
        [MopProp.StepoverFeedrate] = "Feed rate of moves across between passes at cutting depth.",
        [MopProp.StepOver] = "Distance between adjacent passes as a fraction of the tool diameter.",
        [MopProp.CutOrdering] = "DepthFirst finishes each shape to full depth; ByLevel cuts all shapes level by level.",
        [MopProp.CutWidth] = "Total width to cut around the shape; 0 cuts one tool width.",
        [MopProp.InsideOutside] = "Whether the tool centre runs inside or outside the shape.",
        [MopProp.CornerOvercut] = "Cut into inside corners so a square part fits (dog bone).",
        [MopProp.MillingDirection] = "Climb, Conventional or Mixed (alternating by level).",
        [MopProp.CollisionDetection] = "Reserved; has no effect in this version.",
        [MopProp.MaxCrossoverDistance] = "Longest move across that stays at depth, as a fraction of the tool diameter; longer moves retract.",
        [MopProp.RoughingClearance] = "Material left on the walls for a later finishing pass; negative values overcut.",
        [MopProp.OptimisationMode] = "How shapes are ordered to shorten rapid moves.",
        [MopProp.VelocityMode] = "Velocity control mode written to the gcode.",
        [MopProp.SpindleDirection] = "Spindle rotation, CW or CCW.",
        [MopProp.SpindleSpeed] = "Spindle speed in rpm; 0 writes none.",
        [MopProp.SpindleRange] = "Spindle speed range number for machines that use one.",
        [MopProp.ToolNumber] = "Tool number; 0 uses the Part or Machining tool.",
        [MopProp.ToolDiameter] = "Tool diameter; 0 takes it from the tool library.",
        [MopProp.ToolProfile] = "Tool shape; Unspecified takes it from the tool library.",
        [MopProp.LeadInType] = "None, Spiral (ramp down) or Tangent entry into the cut.",
        [MopProp.LeadInSpiralAngle] = "Ramp angle of a spiral lead in, in degrees.",
        [MopProp.LeadInTangentRadius] = "Radius of a tangent lead in arc.",
        [MopProp.LeadInFeedrate] = "Feed rate of the lead in; 0 uses the cut feed rate.",
        [MopProp.LeadOutType] = "None or Tangent exit from the cut.",
        [MopProp.LeadOutSpiralAngle] = "Ramp angle of a spiral lead out, in degrees.",
        [MopProp.LeadOutTangentRadius] = "Radius of a tangent lead out arc.",
        [MopProp.LeadOutFeedrate] = "Feed rate of the lead out; 0 uses the cut feed rate.",
        [MopProp.TabMethod] = "How holding tabs are placed: None, Automatic, Manual, AutomaticOuter or AutomaticInner.",
        [MopProp.TabDistance] = "Distance between automatic tabs along the outline.",
        [MopProp.TabMinimum] = "Minimum number of automatic tabs per shape.",
        [MopProp.TabMaximum] = "Maximum number of automatic tabs per shape.",
        [MopProp.TabSizeThreshold] = "Shapes smaller than this get no automatic tabs; 0 disables the check.",
        [MopProp.TabHeight] = "Height of the tab above the final depth.",
        [MopProp.TabWidth] = "Length of a tab along the outline.",
        [MopProp.TabStyle] = "Square or Triangle profile of the tab, or Skip to leave the tab uncut.",
        [MopProp.TabUseLeadIns] = "Ramp over the tab using the lead in settings.",
        [MopProp.FinishStepover] = "Width of the finishing pass along the walls; 0 turns it off.",
        [MopProp.FinishStepoverAtTargetDepth] = "Cut the finishing pass only at the target depth.",
        [MopProp.RegionFillStyle] = "Pattern used to clear the area inside a pocket.",
        [MopProp.DrillingMethod] = "CannedCycle, SpiralMill_CW, SpiralMill_CCW or CustomScript.",
        [MopProp.HoleDiameter] = "Diameter of holes made by spiral milling; 0 drills with the tool diameter.",
        [MopProp.PeckDistance] = "Depth of each peck of a drilling cycle; 0 drills in one go.",
        [MopProp.RetractHeight] = "Height above the stock the drill retracts to between pecks.",
        [MopProp.Dwell] = "Pause at the bottom of the hole in seconds.",
        [MopProp.SpiralFlatBase] = "Finish the bottom of a spiral milled hole with a flat circle.",
        [MopProp.DrillLeadOut] = "Move sideways at the bottom of the hole before retracting.",
        [MopProp.DrillLeadOutLength] = "Length of the sideways move.",
        [MopProp.CustomScript] = "Gcode written for every hole when the method is CustomScript.",
        [MopProp.ToolVeeAngle] = "Included angle of the V cutter in degrees.",
        [MopProp.Tolerance] = "Accuracy of the carved toolpath.",
        [MopProp.FlatBottomClearing] = "None or SameTool: clear the flat bottom of wide V-carved areas.",
        [MopProp.FlatClearingStepOver] = "Stepover of the flat clearing as a fraction of the tool diameter.",
        [MopProp.InlayMode] = "None, Female (the pocket) or Male (the plug) of an inlay pair.",
        [MopProp.InlayMargin] = "Extra depth margin of an inlay.",
        [MopProp.InlayGap] = "Gap between inlay plug and pocket.",
        [MopProp.CustomMopHeader] = "Gcode written before the MOP.",
        [MopProp.CustomMopFooter] = "Gcode written after the MOP.",
    };

    public static string Text(string property) => Texts.GetValueOrDefault(property, "");
}
