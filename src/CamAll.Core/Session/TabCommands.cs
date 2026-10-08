// WHAT: Holding tab commands of a Profile MOP (cam-toolpath-features.md): Autocalc, add, remove and
// clear manual tabs. Each command is one undo step.
// HOW: Adding or removing a tab switches Tab Method to Manual, as dragging a tab does in the reference
// behaviour; Autocalc sets Automatic and drops the manual positions.
using CamAll.Core.Geometry;
using CamAll.Core.Model;

namespace CamAll.Core.Session;

public static class TabCommands
{
    public static void Autocalc(Workspace ws, Mop mop) => Change(ws, "Autocalc tabs", mop, "Automatic", clear: true, _ => { });

    /// <summary>Adds a tab at `at` (the nearest source shape point is used when generating).</summary>
    public static void Add(Workspace ws, Mop mop, Point3 at) => Change(ws, "Add tab", mop, "Manual", clear: false, tabs => tabs.Add(at));

    /// <summary>Removes the tab nearest to `at` within `tolerance`; false when none is that close.</summary>
    public static bool Remove(Workspace ws, Mop mop, Point3 at, double tolerance)
    {
        var nearest = mop.TabPoints.Where(p => p.DistanceTo(at) <= tolerance).OrderBy(p => p.DistanceTo(at)).Cast<Point3?>().FirstOrDefault();
        if (nearest is not { } hit) return false;
        Change(ws, "Remove tab", mop, "Manual", clear: false, tabs => tabs.Remove(hit));
        return true;
    }

    public static void Clear(Workspace ws, Mop mop) => Change(ws, "Clear tabs", mop, "Manual", clear: true, _ => { });

    private static void Change(Workspace ws, string name, Mop mop, string method, bool clear, Action<List<Point3>> edit)
    {
        if (mop.Type != MopType.Profile) throw new InvalidOperationException("Holding tabs belong to Profile MOPs.");
        var oldTabs = mop.TabPoints.ToList();
        var oldSlot = mop.Properties.Get(MopProp.TabMethod);
        ws.Do(name, () =>
        {
            if (clear) mop.TabPoints.Clear();
            edit(mop.TabPoints);
            mop.Properties.SetValue(MopProp.TabMethod, method);
        }, () =>
        {
            mop.TabPoints.Clear();
            mop.TabPoints.AddRange(oldTabs);
            if (oldSlot.State == PropState.Value) mop.Properties.SetValue(MopProp.TabMethod, oldSlot.Value!);
            else if (oldSlot.State == PropState.Auto) mop.Properties.SetAuto(MopProp.TabMethod);
            else mop.Properties.SetDefault(MopProp.TabMethod);
        });
    }
}
