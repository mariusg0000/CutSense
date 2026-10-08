// WHAT: Preview & Export stage (ui-stages.md): one in-memory gcode preview shown as Toolpaths (CAD view),
// Simulation or read-only G-code text, and exported exactly as shown.
// HOW: _preview is produced on entering the stage and by Update Preview; a content change only marks it
// out of date (status notice, Export disabled), so a running simulation is never rebuilt behind the user.
// Session state only (not in the drawing file).
using Avalonia.Controls;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private enum PreviewView { Toolpaths, Simulation, Gcode }

    private GcodePreview? _preview;
    private PreviewView _previewView;
    private readonly TextBox _gcodeBox = new() { IsReadOnly = true, AcceptsReturn = true, IsVisible = false, FontFamily = new Avalonia.Media.FontFamily("monospace") };

    private bool InOutput => Stages[_workspace].Id == "ws.output";

    private bool PreviewCurrent => _preview is not null && _preview.IsCurrent(_ws);

    private void DefinePreviewCommands()
    {
        Def("out.toolpaths", "Toolpaths", null, () => ShowPreviewView(PreviewView.Toolpaths), () => InOutput, () => _previewView == PreviewView.Toolpaths);
        Def("out.gcode", "G-code", null, () => ShowPreviewView(PreviewView.Gcode), () => InOutput, () => _previewView == PreviewView.Gcode);
        Def("out.update", "Update Preview", null, UpdatePreview, () => InOutput && _ws.Drawing.Machining.AllMops.Any() && !PreviewCurrent);
    }

    /// <summary>Shows Toolpaths or G-code in the view area; Simulation is entered by sim.open.</summary>
    private void ShowPreviewView(PreviewView view)
    {
        LeaveSimulator();
        _previewView = view;
        _gcodeBox.IsVisible = view == PreviewView.Gcode;
        if (_viewColumnView is not null) _viewColumnView.IsVisible = view == PreviewView.Toolpaths;
        RefreshBar();
    }

    private void UpdatePreview()
    {
        if (_ws.ContentRevision != _generatedRevision) RegenerateNow();
        _preview = GcodePreview.Produce(_ws);
        _gcodeBox.Text = _preview.Result.Text;
        if (_simMode) EnterSimulator();
        UpdateStatus();
    }

    /// <summary>On entering the stage: produce the preview when there is none or it is out of date.</summary>
    private void EnterPreviewStage()
    {
        if (_ws.Drawing.Machining.AllMops.Any() && !PreviewCurrent) UpdatePreview();
    }
}
