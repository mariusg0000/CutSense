# Speeds and feeds calculator

WHAT: Dialog from a MOP's context menu that converts between diameter, flutes, tooth load, feed, spindle speed and cutting speed.
HOW: Pure formulas in `SpeedsFeeds`; `Initial` seeds values from the MOP and the library tool. `SpeedsFeedsDialog` has six fields and five calculate buttons.

## Behavior and Contracts

- Metric uses mm/min and m/min; imperial uses in/min and ft/min.
- Formulas that divide by a zero value return nothing (blank result).
- Values are not written back to the MOP.

## References

- `src/CutSense.Core/Cam/SpeedsFeeds.cs`, `src/CutSense.App/SpeedsFeedsDialog.cs`
- Design: [utilities-tools.md](../design/utilities-tools.md)
- Tests: `SpeedsFeedsTests.cs`
