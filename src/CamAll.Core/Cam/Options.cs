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

public enum VCarveMode { Simple, Advanced }
public enum FlatBottomClearing { None, SameTool }

public enum Profile3DMethod { WaterlineRough, WaterlineFinish, Horizontal, Vertical }

public enum StartCorner { LowerLeft, LowerRight, UpperLeft, UpperRight }

public enum RoughingFinishing { Roughing, Finishing }

public enum LatheCutDirection { RightHand, LeftHand }

public enum FlipAxis { X, Y }

public enum BoundaryMethod { ShapeOutline, BoundingBox }

public enum InlayMode { None, Female, Male }
