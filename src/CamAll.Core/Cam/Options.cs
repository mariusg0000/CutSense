// WHAT: Enumerations of the option-valued MOP properties; the values are stored in the
// PropertySet as their names.
namespace CamAll.Core.Cam;

public enum MillingDirection { Climb, Conventional, Mixed }

public enum CutOrdering { DepthFirst, ByLevel }

public enum InsideOutside { Inside, Outside }

public enum OptimisationMode { New, Legacy, None }

public enum LeadMoveType { None, Spiral, Tangent }

public enum TabMethod { None, Automatic, Manual, AutomaticOuter, AutomaticInner }

public enum TabStyle { Square, Triangle, Skip }

public enum RegionFillStyle { HorizontalHatch, VerticalHatch, InsideAndOutsideOffsets, OutsideOffsets, InsideOffsets }

public enum DrillingMethod { CannedCycle, SpiralMill_CW, SpiralMill_CCW, CustomScript }

public enum FlatBottomClearing { None, SameTool }

public enum InlayMode { None, Female, Male }
