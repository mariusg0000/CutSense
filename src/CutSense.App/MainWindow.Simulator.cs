// WHAT: Simulate mode (cam-simulator.md): replaces the viewport by the OpenGL material removal simulator with a
// playback bar (play/pause, step, slider, speed), view buttons, resolution, tool info and the gcode list with the
// current line highlighted. Entered by the sim.open command (Preview & Export stage); any stage switch leaves it.
// HOW: Entering produces the gcode of the document in memory, interprets it (canned cycles expanded) and builds a
// MaterialSimulator on the Machining stock. Playback is a timer that advances the move index; every change calls
// AdvanceTo and Refresh. Session state only.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using CutSense.Core.Cam;
using CutSense.Core.Cam.Simulation;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private static readonly int[] SimResolutions = { 250, 500, 1000, 2000 };
    private static readonly double[] SimSpeeds = { 1, 5, 25, 100, 500 }; // moves per second

    private readonly SimulatorView _simView = new();
    private readonly ListBox _simLines = new() { Width = 220, FontFamily = new Avalonia.Media.FontFamily("monospace"), FontSize = 12 };
    private readonly Slider _simSlider = new() { Minimum = 0, Maximum = 1, Width = 160, Margin = new Thickness(6, 0) };
    private readonly TextBlock _simInfo = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _simPlay = new() { Content = "Play", Focusable = false, MinWidth = 60 };
    private readonly ComboBox _simSpeed = new() { ItemsSource = SimSpeeds.Select(s => $"{s:0}/s").ToList(), SelectedIndex = 3 };
    private readonly ComboBox _simRes = new() { ItemsSource = SimResolutions.Select(r => $"{r} cells").ToList(), SelectedIndex = 2 };
    private readonly DispatcherTimer _simTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private Control? _simPanel, _viewColumnView;
    private Toolpath? _simPath;
    private MaterialSimulator? _sim;
    private bool _simMode, _simUpdating;
    private double _simAccum;

    private Control BuildSimPanel()
    {
        Button B(string text, Action act)
        {
            var b = new Button { Content = text, Focusable = false };
            b.Click += (_, _) => act();
            return b;
        }
        _simPlay.Click += (_, _) => SimPlay(!_simTimer.IsEnabled);
        _simTimer.Tick += (_, _) => SimTick();
        _simSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty && !_simUpdating) SimGoto((int)_simSlider.Value);
        };
        _simRes.SelectionChanged += (_, _) => { if (_simMode) EnterSimulator(); };

        var views = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var v in Enum.GetValues<SimView>()) views.Children.Add(B(v.ToString(), () => _simView.GoTo(v)));
        var bar = new WrapPanel
        {
            Orientation = Orientation.Horizontal, Margin = new Thickness(6),
            Children = { B("|<", () => SimGoto(-1)), B("<", () => SimGoto(_sim!.Position - 1)), _simPlay, B(">", () => SimGoto(_sim!.Position + 1)), _simSpeed, _simSlider, _simRes, views, _simInfo },
        };
        _simLines.Styles.Add(new Avalonia.Styling.Style(x => Avalonia.Styling.Selectors.OfType<ListBoxItem>(x))
        {
            Setters = { new Avalonia.Styling.Setter(PaddingProperty, new Thickness(4, 0)), new Avalonia.Styling.Setter(MinHeightProperty, 0.0) },
        });
        DockPanel.SetDock(bar, Dock.Bottom);
        DockPanel.SetDock(_simLines, Dock.Right);
        var panel = new DockPanel { IsVisible = false };
        panel.Children.Add(bar);
        panel.Children.Add(_simLines);
        panel.Children.Add(_simView);
        _simPanel = panel;
        return panel;
    }

    private void DefineSimulatorCommands() => Def("sim.open", "Simulate", null, ToggleSimulator, null, () => _simMode);

    private void ToggleSimulator()
    {
        if (_simMode) { LeaveSimulator(); return; }
        var output = Array.FindIndex(Stages, st => st.Id == "ws.output");
        if (_workspace != output) SetWorkspace(output);
        EnterSimulator();
    }

    private void EnterSimulator()
    {
        SimPlay(false);
        var machining = _ws.Drawing.Machining;
        if (!machining.Stock.IsDefined) { _ws.Log(Severity.Warning, "Simulation needs a stock: set Stock size in Machining."); return; }
        if (_preview is null) { _ws.Log(Severity.Warning, "Nothing to simulate: add machining operations."); return; }
        var libs = _ws.Libraries;
        var text = _preview!.Result.Text;
        _simPath = NcInterpreter.Parse(text, NcDistanceMode.Absolute, NcArcCenterMode.Relative, expandCycles: true);
        // The tool each T number stands for is the one its MOPs resolve to (MOP overrides included); other numbers come from the library.
        var mopTools = new Dictionary<int, SimTool>();
        foreach (var mop in machining.AllMops)
        {
            var ctx = new MopContext(machining, machining.PartOf(mop)!, mop, new PresetResolver(libs.Presets));
            var rt = ctx.ResolveTool(libs.Tools.FirstOrDefault());
            if (rt.Diameter > 0) mopTools.TryAdd(ctx.ToolNumber, new SimTool(rt.Diameter, rt.Profile, rt.Entry?.VeeAngle ?? 0));
        }
        var fallback = mopTools.Values.FirstOrDefault();
        _sim = new MaterialSimulator(machining.Stock, _simPath.Moves,
            n => mopTools.TryGetValue(n, out var t) ? t : MaterialSimulator.ResolveTool(n, libs.Tools, fallback),
            SimResolutions[Math.Max(_simRes.SelectedIndex, 0)]);
        _simView.Simulator = _sim;
        _simLines.ItemsSource = text.Split('\n');
        _simUpdating = true;
        _simSlider.Maximum = Math.Max(_simPath.Moves.Count - 1, 1);
        _simSlider.Value = 0;
        _simUpdating = false;
        _simMode = true;
        _simPanel!.IsVisible = true;
        _viewColumnView!.IsVisible = false;
        _previewView = PreviewView.Simulation;
        _gcodeBox.IsVisible = false;
        SimGoto(-1);
        RefreshBar();
    }

    private void LeaveSimulator()
    {
        if (!_simMode) return;
        SimPlay(false);
        _simMode = false;
        _simPanel!.IsVisible = false;
        _viewColumnView!.IsVisible = true;
        _previewView = PreviewView.Toolpaths;
        RefreshBar();
    }

    private void SimPlay(bool on)
    {
        if (on && _sim is not null && _sim.Position >= _simPath!.Moves.Count - 1) SimGoto(-1);
        _simTimer.IsEnabled = on;
        _simPlay.Content = on ? "Pause" : "Play";
    }

    private void SimTick()
    {
        _simAccum += SimSpeeds[Math.Max(_simSpeed.SelectedIndex, 0)] * _simTimer.Interval.TotalSeconds;
        var step = (int)_simAccum;
        _simAccum -= step;
        if (step > 0) SimGoto(_sim!.Position + step);
        if (_sim!.Position >= _simPath!.Moves.Count - 1) SimPlay(false);
    }

    private void SimGoto(int index)
    {
        if (_sim is null || _simPath is null) return;
        index = Math.Clamp(index, -1, _simPath.Moves.Count - 1);
        _sim.AdvanceTo(index);
        _simView.Refresh();
        _simUpdating = true;
        _simSlider.Value = Math.Max(index, 0);
        _simUpdating = false;
        var line = index >= 0 ? _simPath.Moves[index].Line : 0;
        if (line > 0 && line <= ((string[])_simLines.ItemsSource!).Length) { _simLines.SelectedIndex = line - 1; _simLines.ScrollIntoView(line - 1); }
        var tool = _sim.CurrentTool;
        var p = _sim.ToolPosition;
        _simInfo.Text = $"Line {line}  T{_sim.ToolNumber}" + (tool is null ? "" : $" {tool.Profile} Ø{tool.Diameter:0.###}")
            + $"  X{p.X:0.###} Y{p.Y:0.###} Z{p.Z:0.###}"
            + (_sim.MissingTools.Count > 0 ? $"  Missing tool data: T{string.Join(", T", _sim.MissingTools)}" : "")
            + (_sim.RapidHits.Count > 0 ? $"  Rapid through material: line {_sim.RapidHits[0]}" : "");
    }
}
