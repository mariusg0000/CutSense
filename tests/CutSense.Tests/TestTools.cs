// WHAT: Test helpers for the tool library: one-off tools bound to a MOP, and a standard mm library.
// HOW: `Use` stores a one-tool library per MOP (tool number 1) so generator tests can pick any diameter;
// `Standard` is the shared library of the tool-selection tests.
using System.Runtime.CompilerServices;
using CutSense.Core.Model;

namespace CutSense.Tests;

internal static class TestTools
{
    private static readonly ConditionalWeakTable<Mop, ToolLibrary> Libraries = new();

    /// <summary>Gives the MOP tool number 1 of a private library holding one tool; diameter 0 gives it no tool.</summary>
    public static void Use(Mop mop, double diameter, ToolProfile profile = ToolProfile.EndMill, double vee = 0)
    {
        Libraries.Remove(mop);
        if (diameter <= 0)
        {
            mop.Properties.SetValue(MopProp.ToolNumber, 0.0);
            return;
        }
        var lib = new ToolLibrary("Default-mm");
        lib.Add(new Tool { Index = 1, Diameter = diameter, Profile = profile, VeeAngle = vee });
        Libraries.Add(mop, lib);
        mop.Properties.SetValue(MopProp.ToolNumber, 1.0);
    }

    /// <summary>Adds a tool to the workspace's mm tool library (unique index) and gives it to the MOP.</summary>
    public static void Install(CutSense.Core.Session.Workspace ws, Mop mop, double diameter, ToolProfile profile = ToolProfile.EndMill, double vee = 0)
    {
        var lib = ws.Libraries.Tools.First(t => t.Name == "Default-mm");
        var index = lib.Tools.Max(t => t.Index) + 1;
        lib.Add(new Tool { Index = index, Diameter = diameter, Profile = profile, VeeAngle = vee });
        mop.Properties.SetValue(MopProp.ToolNumber, (double)index);
    }

    /// <summary>Adds a flat end mill to the MOP's private library and makes it the V-Carve Flat Clearing Tool; returns its number.</summary>
    public static int AddFlat(Mop mop, double diameter)
    {
        var lib = Of(mop)!;
        var index = lib.Tools.Max(t => t.Index) + 1;
        lib.Add(new Tool { Index = index, Diameter = diameter, Profile = ToolProfile.EndMill });
        mop.Properties.SetValue(MopProp.FlatClearingTool, (double)index);
        return index;
    }

    /// <summary>Same for a workspace MOP: the tool joins the workspace mm library.</summary>
    public static int InstallFlat(CutSense.Core.Session.Workspace ws, Mop mop, double diameter)
    {
        var lib = ws.Libraries.Tools.First(t => t.Name == "Default-mm");
        var index = lib.Tools.Max(t => t.Index) + 1;
        lib.Add(new Tool { Index = index, Diameter = diameter, Profile = ToolProfile.EndMill });
        mop.Properties.SetValue(MopProp.FlatClearingTool, (double)index);
        return index;
    }

    public static ToolLibrary? Of(Mop mop) => Libraries.TryGetValue(mop, out var lib) ? lib : null;

    /// <summary>mm library: 1 end mill 6, 2 V 90° Ø12, 3 V 60° Ø6, 4 drill 3, 5 lathe tool.</summary>
    public static ToolLibrary Standard()
    {
        var lib = new ToolLibrary("Default-mm");
        lib.Add(new Tool { Index = 1, Diameter = 6, Profile = ToolProfile.EndMill });
        lib.Add(new Tool { Index = 2, Diameter = 12, Profile = ToolProfile.VCutter, VeeAngle = 90 });
        lib.Add(new Tool { Index = 3, Diameter = 6, Profile = ToolProfile.VCutter, VeeAngle = 60 });
        lib.Add(new Tool { Index = 4, Diameter = 3, Profile = ToolProfile.Drill });
        lib.Add(new Tool { Index = 5, Diameter = 3, Profile = ToolProfile.Lathe });
        return lib;
    }
}
