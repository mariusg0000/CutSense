# CAM toolpath features: lead moves, holding tabs, side profiles

WHAT: Features modifying toolpaths: lead in/out moves for Profile and Pocket, holding tabs (bridges) and side profiles for Profile. Lead moves reduce stress on parts and tools and are essential for cutters that cannot plunge.
HOW: `LeadMoves`, `Tabs`, and `SideProfile` resolve MOP properties through `MopContext` and are applied by Profile/Pocket generators (see [operations-2d.md](operations-2d.md), [operations-common.md](operations-common.md)); lead feedrates are applied at gcode post (see [gcode/output.md](../gcode/output.md)). Manual tab points are drawn in viewport (see [ui/viewport.md](../ui/viewport.md)).

## Scope

Delivered: lead moves in Profile and Pocket, holding tabs and side profiles in Profile. Planned: spiral lead-out, lead moves for 3D Profile, tab dragging, Inner/Outer Tab Scale effect, Adjust Cut Width roughing, automatic 3D tabs.

## Constraints

- Tab guidance: bigger tabs hold securely but need cleanup; too small tabs risk part breaking free; metals allow smaller tabs than wood or plastics.
- Holding tabs are per source shape; a tab cannot be assigned to wrong side of narrow shape by contour assignment.

## Requirements

### [X] Lead move properties and feedrates

Lead In Move and Lead Out Move composites apply to Profile and Pocket only: Lead Move Type None, Spiral, Tangent; Spiral Angle; Tangent Radius; Lead Move Feedrate, where 0 uses Cut Feedrate. None is direct plunge/retract.
Sources: `src/CutSense.Core/Cam/LeadMoves.cs` (`LeadSettings.ReadIn`), `src/CutSense.Core/Cam/LeadMoves.cs` (`LeadSettings.ReadOut`), `src/CutSense.Core/Post/GcodePost.cs` (`Feed`), `src/CutSense.Core/Model/MopSchema.cs` (`MopSchema.All`)

### [X] Spiral lead-in

Closed contours only; open shape warns and plunges. Spiral Angle 0 follows contour once descending previous level to next, with single flat pass at final depth only. Positive angle (capped 89 degrees) descends at that angle over as many circuits as needed, remainder and following level pass at constant Z. In Profile, spiral lead-in is disabled with warning (plunge used) when holding tabs active.
Sources: `src/CutSense.Core/Cam/LeadMoves.cs` (`LeadMoves.LeadIn`), `src/CutSense.Core/Cam/ProfileGenerator.cs` (`ProfileGenerator.Generate`), `tests/CutSense.Tests/ProfileTests.cs` (`Spiral_AngleZero_ThreeLoopsThenOneFlatCircle`), `tests/CutSense.Tests/ProfileTests.cs` (`Spiral_Angle15_RampsAtAngleThenLevelPassPerLevel`), `tests/CutSense.Tests/ProfileTests.cs` (`Spiral_OpenShape_WarnsAndPlunges`)

### [X] Tangent lead-in and lead-out

Tangent lead-in is circular arc meeting toolpath start tangentially on waste side, minimum quarter circle; Spiral Angle extends sweep, possibly several turns, never steeper than angle. Non-positive Tangent Radius warns and plunges. Tangent lead-out is flat arc leaving contour end tangentially on waste side at current Z.
Sources: `src/CutSense.Core/Cam/LeadMoves.cs` (`LeadMoves.LeadIn`), `src/CutSense.Core/Cam/LeadMoves.cs` (`LeadMoves.LeadOut`), `tests/CutSense.Tests/ProfileTests.cs` (`Tangent_LeadInAndOut_MeetPathTangentiallyOnTheWasteSide`), `tests/CutSense.Tests/ProfileTests.cs` (`Tangent_BadRadius_WarnsAndPlunges`)

### [X] Holding tab placement

Profile Holding Tabs composite: Tab Method None, Automatic, Manual, AutomaticOuter, AutomaticInner. Automatic count is rounded perimeter/Tab Distance (0 gives Minimum), clamped between Minimum and Maximum, skipped below Size Threshold; Outer/Inner select by even-odd nesting depth. Manual points go to nearest source shape. Tab Height is from Target Depth up; tab zone length is Width plus tool diameter. Tab height reaching Stock Surface warns and disables tabs.
Sources: `src/CutSense.Core/Cam/Tabs.cs` (`Tabs.Plan`), `src/CutSense.Core/Cam/ProfileGenerator.cs` (`ProfileGenerator.Generate`), `tests/CutSense.Tests/ProfileTests.cs` (`Plan_CountIsRoundedDistanceClampedToMinAndMax`), `tests/CutSense.Tests/ProfileTests.cs` (`Plan_OuterAndInnerOnlyTakeTheirShapes`)

### [X] Holding tab styles and cutting

Tabs bend toolpath at levels below tab top: Square rises/drops vertically, Triangle ramps 45 degrees both sides, Skip crosses tab top with rapid. Square Use Lead Ins leaves tab trailing edge on ramp at Lead In Spiral Angle (45 degrees if angle 0), avoiding vertical plunge. Closed contour restarts outside all tabs; tab zones merging where ramps meet are combined; tab not fitting open contour is dropped with warning.
Sources: `src/CutSense.Core/Cam/Tabs.cs` (`Tabs.Follow`), `src/CutSense.Core/Cam/Tabs.cs` (`Tabs.Zones`), `src/CutSense.Core/Cam/Tabs.cs` (`Tabs.RestartOutsideTabs`), `tests/CutSense.Tests/ProfileTests.cs` (`Square_TabsHoldTheToolAtTabTopForWidthPlusToolDiameter`), `tests/CutSense.Tests/ProfileTests.cs` (`Triangle_RampsDownAtFortyFiveDegreesAndSkipCrossesWithRapid`), `tests/CutSense.Tests/ProfileTests.cs` (`Square_WithLeadIns_LeavesTheTabOnARamp`)

### [X] Manual tab commands

Autocalc sets Tab Method Automatic and clears manual points. Add Tab, Remove Tab (nearest point within tolerance), and Clear set Tab Method Manual; each command is one undo step. Manual points persist on MOP.
Sources: `src/CutSense.Core/Session/TabCommands.cs` (`TabCommands.Autocalc`), `src/CutSense.Core/Session/TabCommands.cs` (`TabCommands.Add`), `src/CutSense.Core/Session/TabCommands.cs` (`TabCommands.Remove`), `src/CutSense.Core/Session/TabCommands.cs` (`TabCommands.Clear`)

### [X] Side profile methods

Side Profile composite on Profile MOP: Method None, Slope (Value angle from vertical), Convex Radius, Concave Radius (Value radius). Sign reverses effect; offset is added to tool-centre offset, so positive value widens outside and narrows inside with depth, mirrored for inside. Radii end at radius depth, side vertical below. Shaped side warns when single depth level gives no Depth Increment progression.
Sources: `src/CutSense.Core/Cam/SideProfile.cs` (`SideProfile.Offset`), `src/CutSense.Core/Cam/ProfileGenerator.cs` (`ProfileGenerator.Generate`), `tests/CutSense.Tests/SideProfileTests.cs` (`Slope45_Outside_OffsetGrowsWithDepth`), `tests/CutSense.Tests/SideProfileTests.cs` (`Slope45_Inside_IsMirrored`), `tests/CutSense.Tests/SideProfileTests.cs` (`Radii_StartVerticalAndEndAtTheRadius`)

### [ ] Spiral lead-out and descending tangent lead-out

Description: Spiral lead-out and tangent lead-out descending in Z at Spiral Angle (possibly several loops for shallow angles), as tangent lead-in does.
Acceptance: Spiral Lead Out produces ramped exit; Tangent Lead Out with Spiral Angle descends along arc instead of flat exit.

### [ ] Lead moves for 3D Profile

Description: Lead In/Out moves apply to 3D Profile toolpaths in addition to Profile and Pocket.
Acceptance: 3D Profile with Tangent lead-in enters surface toolpath tangentially on waste side.

### [ ] Tab dragging and invalid-tab display

Description: tabs shown as rectangles around source shapes and can be dragged (moving switches Tab Method to Manual); tab with red cross cannot be applied, often on corner, moving fixes it and cross disappears after regeneration. Viewport display in [ui/viewport.md](../ui/viewport.md).
Acceptance: dragging tab rectangle sets Manual; invalid tab shows red cross until moved and regenerated.

### [ ] Inner and Outer Tab Scale effect

Description: machining-level Inner/Outer Tab Scale extend/contract tab rectangle toward/away from source shape. Reducing inner scale fixes narrow source shape where rectangle reaches far-side toolpath and tabs assign to wrong side. Properties exist and persist, but generator assignment per source shape makes scales have no effect.
Acceptance: with 5 mm wide slot shape and default scales tab appears on wrong side; with reduced Inner Tab Scale it does not.

### [ ] Adjust Cut Width roughing

Description: Side Profile Adjust Cut Width true also machines all stock layers above and on calculated profile, suited for roughing; false follows only calculated profile.
Acceptance: Adjust Cut Width true leaves no uncut stock above slope.

### [ ] 3D holding tabs

Description: holding tabs for 3D Profile toolpaths; automatic 3D tabs are not available, manual method is in [operations-3d.md](operations-3d.md).
Acceptance: 3D Profile toolpath leaves holding bridges at specified positions when cutting through stock.
