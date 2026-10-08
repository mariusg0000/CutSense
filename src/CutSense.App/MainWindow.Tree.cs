// WHAT: Drawing tree operations of the main window (document-model.md, cam-operations-common.md):
// the tree context menu (layers, Parts, MOPs), rename, MOP clipboard and Paste format, and the
// Draw - Point List generators.
// HOW: All edits go through TreeCommands / PointCommands (one undo step each). The clipboard carries
// either entities (EditCommands.CopyText) or MOPs (TreeCommands.CopyMopsText); Copy, Cut and Paste pick
// the kind from what is selected / what the clipboard text holds.
using Avalonia.Controls;
using Avalonia.Input.Platform;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public partial class MainWindow
{
    private List<Mop> SelectedMops() => _tree.SelectedObjects.OfType<Mop>().ToList();

    /// <summary>MOPs travel when MOP nodes are selected and no drawing object is.</summary>
    private bool MopsSelected() => !HasSel() && SelectedMops().Count > 0;

    private void DefineTreeCommands()
    {
        Def("edit.copy", "Copy", "Ctrl+C", () => _ = CopyToClipboard(cut: false), () => HasSel() || MopsSelected());
        Def("edit.cut", "Cut", "Ctrl+X", () => _ = CopyToClipboard(cut: true), () => HasSel() || MopsSelected());
        Def("edit.pasteFormat", "Paste Format", "Ctrl+Shift+V", () => _ = PasteFormatFromClipboard(), () => SelectedMops().Count > 0);
        Def("edit.rename", "Rename", "F2", () => _ = RenameSelected(), () => _tree.SelectedObjects.Count() == 1 && TreeCommands.NameOf(_tree.SelectedObjects.First()) != "");

        Def("tab.auto", "Autocalc", null, () => TabCommands.Autocalc(_ws, TabMop()!), () => TabMop(false) is not null);
        Def("tab.add", "Add Tab", null, () =>
        {
            var mop = TabMop()!;
            StartEdit(() => new PickPointsTool(_ws, "Add tab", new[] { "click on the source shape where the tab goes" }, p => TabCommands.Add(_ws, mop, p[0])));
        }, () => TabMop(false) is not null);
        Def("tab.remove", "Remove Tab", null, () =>
        {
            var mop = TabMop()!;
            StartEdit(() => new PickPointsTool(_ws, "Remove tab", new[] { "click on the tab to remove" }, p =>
            {
                if (!TabCommands.Remove(_ws, mop, p[0], 10 / _view.Camera.Scale)) Notice("No tab near that point.");
            }));
        }, () => TabMop(false) is not null);
        Def("tab.clear", "Clear Tabs", null, () => TabCommands.Clear(_ws, TabMop()!), () => TabMop(false) is not null);

        void Points(string id, string title, string prompt, double initial, Action<double> run) =>
            Def(id, title, null, () => _ = WithNumber(title.TrimEnd('.'), prompt, initial, run), HasSel);
        Points("pt.divide", "Divide Geometry...", "Number of segments:", 4, v => Report(PointCommands.Divide(_ws, Sel(), (int)v)));
        Points("pt.step", "Step Around Geometry...", "Distance between points:", 5, v => Report(PointCommands.StepAround(_ws, Sel(), v)));
        Points("pt.fill", "Fill Geometry...", "Step between points:", 2, v => Report(PointCommands.Fill(_ws, Sel(), v, offsetRows: false)));
        Points("pt.offsetFill", "Offset Fill Geometry...", "Step between points:", 2, v => Report(PointCommands.Fill(_ws, Sel(), v, offsetRows: true)));
        Def("pt.centers", "Centers Of Geometry", null, () => Report(PointCommands.Centers(_ws, Sel())), HasSel);
        Def("pt.extents", "Extents Of Geometry", null, () => Report(PointCommands.Extents(_ws, Sel())), HasSel);
    }

    /// <summary>The selected Profile MOP the tab commands act on.</summary>
    private Mop? TabMop(bool required = true)
    {
        var mop = SelectedMops().Count == 1 ? SelectedMops()[0] : null;
        if (mop is { Type: MopType.Profile }) return mop;
        return required ? throw new InvalidOperationException("Select one Profile MOP first.") : null;
    }

    private void Report(int points) => Notice($"{points} points created.");

    private async Task CopyToClipboard(bool cut)
    {
        var mops = MopsSelected();
        var text = mops ? TreeCommands.CopyMopsText(SelectedMops()) : EditCommands.CopyText(Sel());
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard) await clipboard.SetTextAsync(text);
        if (cut) DeleteSelection();
    }

    private async Task PasteFromClipboard()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        var text = await clipboard.TryGetTextAsync();
        var ok = !string.IsNullOrEmpty(text) && (TreeCommands.ParseMops(text).Count > 0
            ? TreeCommands.PasteMops(_ws, text, TargetPart())
            : EditCommands.Paste(_ws, text));
        if (!ok) Notice("The clipboard holds no CutSense objects.");
    }

    private async Task PasteFormatFromClipboard()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        var text = await clipboard.TryGetTextAsync();
        if (string.IsNullOrEmpty(text) || !TreeCommands.PasteFormat(_ws, text, SelectedMops())) Notice("The clipboard holds no copied MOP.");
    }

    /// <summary>The Part a pasted MOP goes to: the selected Part, the Part of the selected MOP, else the active one.</summary>
    private Part TargetPart()
    {
        var machining = _ws.Drawing.Machining;
        var selected = _tree.SelectedObjects.FirstOrDefault();
        return selected switch
        {
            Part p => p,
            Mop m => machining.PartOf(m) ?? machining.AddPart(),
            _ => machining.ActivePart ?? machining.AddPart(),
        };
    }

    private async Task RenameSelected()
    {
        var node = _tree.SelectedObjects.First();
        if (CadLocked && node is Layer) { Notice("Geometry locked · edit it in Design"); return; }
        if (await Dialogs.Ask(this, "Rename", "New name:", TreeCommands.NameOf(node)) is { } name)
            try { TreeCommands.Rename(_ws, node, name); }
            catch (ArgumentException e) { Notice(e.Message); }
    }

    // ------------------------------------------------------------------ tree context menu

    private void BuildTreeMenu()
    {
        _tree.ContextMenu = new ContextMenu();
        _tree.ContextMenu.Opening += (_, _) => FillTreeMenu(_tree.ContextMenu);
    }

    private void FillTreeMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        void Add(string title, Action run, bool enabled = true)
        {
            var item = new MenuItem { Header = title, IsEnabled = enabled };
            item.Click += (_, _) =>
            {
                try { run(); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException)
                {
                    _ws.Log(Severity.Error, e.Message);
                }
                _view.MarkDirty();
            };
            menu.Items.Add(item);
        }
        void AddAsync(string title, Func<Task> run, bool enabled = true) => Add(title, () => _ = run(), enabled);

        var nodes = _tree.SelectedObjects.ToList();
        switch (nodes.Count == 1 ? nodes[0] : null)
        {
            case Drawing:
                Add("Show all layers", () => TreeCommands.ShowAll(_ws));
                AddAsync("New layer...", NewLayer);
                break;
            case Layer layer:
                AddAsync("New layer...", NewLayer);
                Add("Set active", () => TreeCommands.SetActive(_ws, layer));
                Add(layer.Visible ? "Hide" : "Show", () => _ws.ToggleVisible(new object[] { layer }));
                Add("Hide all but this", () => TreeCommands.HideAllBut(_ws, layer));
                Add("Show all layers", () => TreeCommands.ShowAll(_ws));
                menu.Items.Add(new Separator());
                Add("Select all on layer", () => _ws.Select(layer.Entities.ToList()));
                Add("Move selection here", () => TreeCommands.MoveToLayer(_ws, Sel(), layer), HasSel() && !CadLocked);
                Add("Clear layer", () => _ws.DeleteEntities(layer.Entities.ToList()), layer.Entities.Count > 0);
                menu.Items.Add(new Separator());
                AddAsync("Rename...", RenameSelected);
                Add("Delete", DeleteSelection);
                break;
            case Machining:
                Add("New part", () => TreeCommands.AddPart(_ws));
                Add("Generate toolpaths", () => RegenerateNow());
                Add("Produce gcode", () => Run("mach.produce"));
                break;
            case Part part:
                Add("New part", () => TreeCommands.AddPart(_ws));
                Add("Set active", () => TreeCommands.SetActivePart(_ws, part));
                Add(part.Enabled ? "Exclude from machining" : "Include in machining", () => _ws.ToggleEnabled(new object[] { part }));
                Add("Paste MOPs", () => _ = PasteFromClipboard());
                Add("Produce gcode", () => _ = ProduceGcode(part, null));
                Add("Nest to point list", () => NestToPointList(part));
                menu.Items.Add(new Separator());
                AddAsync("Rename...", RenameSelected);
                Add("Delete", DeleteSelection);
                break;
            case Mop mop:
                FillMopMenu(menu, mop, Add, AddAsync);
                break;
            case EntityGroup group:
                Add(_ws.Drawing.GroupMembers(group).Any(e => e.Visible) ? "Hide" : "Show", () => _ws.ToggleVisible(new object[] { group }));
                Add("Ungroup", () => Run("edit.ungroup"), !CadLocked);
                AddAsync("Rename...", RenameSelected, !CadLocked);
                Add("Delete", DeleteSelection);
                break;
            case Entity entity:
                Add(entity.Visible ? "Hide" : "Show", () => _ws.ToggleVisible(new object[] { entity }));
                Add("Group selected", () => Run("edit.group"), Sel().Count > 1 && !CadLocked);
                Add("Ungroup", () => Run("edit.ungroup"), entity.GroupId != 0 && !CadLocked);
                menu.Items.Add(new Separator());
                Add("Copy", () => Run("edit.copy"));
                Add("Cut", () => Run("edit.cut"));
                Add("Delete", DeleteSelection);
                break;
            default:
                if (nodes.Count > 1 && nodes.All(o => o is Entity))
                {
                    var entities = nodes.Cast<Entity>().ToList();
                    Add(entities.All(e => e.Visible) ? "Hide" : "Show", () => _ws.ToggleVisible(nodes.ToArray()));
                    Add("Group selected", () => Run("edit.group"), !CadLocked);
                    Add("Ungroup", () => Run("edit.ungroup"), entities.Any(e => e.GroupId != 0) && !CadLocked);
                    menu.Items.Add(new Separator());
                    Add("Copy", () => Run("edit.copy"));
                    Add("Cut", () => Run("edit.cut"));
                    Add("Delete", DeleteSelection);
                }
                else if (nodes.Any(o => o is Mop))
                {
                    Add("Copy", () => Run("edit.copy"));
                    Add("Cut", () => Run("edit.cut"));
                    Add("Delete", DeleteSelection);
                }
                break;
        }
    }

    private void FillMopMenu(ContextMenu menu, Mop mop, Action<string, Action, bool> add, Action<string, Func<Task>, bool> addAsync)
    {
        var part = _ws.Drawing.Machining.PartOf(mop)!;
        var index = part.Mops.IndexOf(mop);
        add("Copy", () => Run("edit.copy"), true);
        add("Cut", () => Run("edit.cut"), true);
        add("Paste", () => _ = PasteFromClipboard(), true);
        add("Paste format", () => Run("edit.pasteFormat"), true);
        menu.Items.Add(new Separator());
        add("Move up", () => TreeCommands.Nudge(_ws, mop, -1), index > 0);
        add("Move down", () => TreeCommands.Nudge(_ws, mop, 1), index < part.Mops.Count - 1);
        addAsync("Rename...", RenameSelected, true);
        add(mop.Enabled ? "Exclude from machining" : "Include in machining", () => _ws.ToggleEnabled(new object[] { mop }), true);
        menu.Items.Add(new Separator());
        add("Generate toolpaths", () => _ws.GenerateToolpaths(mop), true);
        add("Produce gcode", () => _ = ProduceGcode(null, mop), true);
        add("Speeds and feeds...", () => _ = SpeedsFeeds(part, mop), true);
        add("Toolpath to geometry", () => ToolpathToGeometry(mop), _ws.Toolpaths.ContainsKey(mop));
        if (mop.Type == MopType.NcFile)
            add("Edit source file", () => OpenExternal(_ws.ContextFor(part, mop).GetString(MopProp.SourceFile), _options.GcodeEditor), true);
        add("Delete", DeleteSelection, true);
    }

    private void NestToPointList(Part part)
    {
        var list = _ws.NestToPointList(part);
        _ws.Log(Severity.Info, list is null ? "Generate toolpaths first: the Part has none." : $"Point list with {list.Points.Count} nest positions added.", null, 2);
    }

    private async Task SpeedsFeeds(Part part, Mop mop)
    {
        var ctx = _ws.ContextFor(part, mop);
        await SpeedsFeedsDialog.Show(this, _ws.Drawing.Units, Core.Cam.SpeedsFeeds.Initial(ctx, _ws.ToolsFor(ctx)));
    }

    private async Task NewLayer()
    {
        if (CadLocked) { Notice("Geometry locked · edit it in Design"); return; }
        if (await Dialogs.Ask(this, "New layer", "Name:", $"Layer{_ws.Drawing.Layers.Count + 1}") is { } name && name.Trim() != "")
            TreeCommands.AddLayer(_ws, name.Trim());
    }
}
