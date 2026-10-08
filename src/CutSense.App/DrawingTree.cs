// WHAT: The Drawing tab tree (document-model.md): Drawing -> Layers -> Entities and Machining -> Parts
// -> MOPs, kept in sync with the Workspace selection.
// HOW: The tree is rebuilt from the document on every change; expansion state is remembered by the
// node object. Entity nodes mirror Workspace.Selection both ways (guarded by `_syncing`); selecting
// other node types raises NodeSelected for the property grid. Each node's Tag is the model object.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;
using CutSense.Core.Model;
using CutSense.Core.Session;

namespace CutSense.App;

public sealed class DrawingTree : TreeView
{
    // A subclass of a templated control needs the base control's theme.
    protected override Type StyleKeyOverride => typeof(TreeView);

    private readonly Workspace _ws;
    private readonly HashSet<object> _collapsed = new();
    private bool _syncing;

    /// <summary>Tag of the "Groups" folder node.</summary>
    private const string GroupsFolder = "Groups";

    public DrawingTree(Workspace ws)
    {
        _ws = ws;
        SelectionMode = SelectionMode.Multiple;
        _ws.Changed += Rebuild;
        _ws.SelectionChanged += SyncFromWorkspace;
        SelectionChanged += OnSelectionChanged;
        AddHandler(PointerPressedEvent, OnPressed, handledEventsToo: true);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) => e.DragEffects = _dragMop is not null && DropTarget(e.Source) is not null ? DragDropEffects.Move : DragDropEffects.None);
        AddHandler(DragDrop.DropEvent, OnDrop);
        Rebuild();
    }

    /// <summary>Case-insensitive name filter; the tree shows matching nodes with their parents.</summary>
    public string Filter
    {
        get => _filter;
        set { _filter = value.Trim(); Rebuild(); }
    }

    private string _filter = "";

    /// <summary>A MOP was dragged onto another MOP (placed at its index) or a Part (appended).</summary>
    public event Action<Mop, Part, int>? MopDropped;

    private Mop? _dragMop;
    private PointerPressedEventArgs? _press;

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        _press = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? e : null;
        _dragMop = _press is null ? null : (TagOf(e.Source) as Mop);
    }

    protected override async void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragMop is not { } mop || _press is not { } press || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (Math.Abs(e.GetPosition(this).Y - press.GetPosition(this).Y) < 6) return;
        _press = null;
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(mop.Name));
        await DragDrop.DoDragDropAsync(press, data, DragDropEffects.Move);
        _dragMop = null;
    }

    private static object? TagOf(object? source) =>
        (source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.Tag;

    private object? DropTarget(object? source) => TagOf(source) is Mop or Part ? TagOf(source) : null;

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var mop = _dragMop;
        _dragMop = null;
        if (mop is null) return;
        switch (DropTarget(e.Source))
        {
            case Part part: MopDropped?.Invoke(mop, part, part.Mops.Count); break;
            case Mop over:
                var owner = _ws.Drawing.Machining.PartOf(over);
                if (owner is not null) MopDropped?.Invoke(mop, owner, owner.Mops.IndexOf(over));
                break;
        }
    }

    /// <summary>The single selected non-entity node, or the single selected entity; null otherwise.</summary>
    public event Action<object?>? NodeSelected;

    /// <summary>The model objects of the selected nodes.</summary>
    public IEnumerable<object> SelectedObjects => SelectedItems.OfType<TreeViewItem>().Select(i => i.Tag).OfType<object>().Distinct();

    private void Rebuild()
    {
        var keep = SelectedObjects.ToList();
        _syncing = true;
        Items.Clear();
        SelectedItems.Clear(); // removed containers may linger in the selection
        var d = _ws.Drawing;
        var root = Node(d, d.Name == "" ? "Drawing" : d.Name, "node.drawing", null);
        foreach (var layer in d.Layers)
        {
            var color = Color.FromRgb(layer.Color.R, layer.Color.G, layer.Color.B);
            var name = layer.Name + (layer == d.ActiveLayer ? " (active)" : "");
            var layerMatch = Matches(layer.Name);
            var ln = Node(layer, name, "node.layer", color, layer.Visible ? 1 : 0.45);
            foreach (var e in layer.Entities.Where(e => layerMatch || Matches(e.Label))) ln.Items.Add(Node(e, e.Label, "node.entity", null, e.Visible ? 1 : 0.45));
            if (layerMatch || ln.Items.Count > 0) root.Items.Add(ln);
        }
        var gn = Node(GroupsFolder, "Groups", "node.group", null);
        foreach (var g in d.Groups)
        {
            var members = d.GroupMembers(g).ToList();
            if (members.Count == 0) continue;
            var groupMatch = Matches(g.Name);
            var item = Node(g, $"{g.Name} ({members.Count})", "node.group", null, members.Any(e => e.Visible) ? 1 : 0.45);
            foreach (var e in members.Where(e => groupMatch || Matches(e.Label))) item.Items.Add(Node(e, e.Label, "node.entity", null, e.Visible ? 1 : 0.45));
            if (groupMatch || item.Items.Count > 0) gn.Items.Add(item);
        }
        if (gn.Items.Count > 0) root.Items.Add(gn);
        var m = Node(d.Machining, "Machining", "node.machining", null);
        foreach (var part in d.Machining.Parts)
        {
            var partMatch = Matches(part.Name);
            var pn = Node(part, part.Name, "node.part", null, part.Enabled ? 1 : 0.45);
            foreach (var mop in part.Mops.Where(mop => partMatch || Matches(mop.Name))) pn.Items.Add(Node(mop, mop.Name, "node.mop", null, mop.Enabled ? 1 : 0.45));
            if (partMatch || pn.Items.Count > 0) m.Items.Add(pn);
        }
        if (Filter.Length == 0 || m.Items.Count > 0) root.Items.Add(m);
        Items.Add(root);
        foreach (var obj in keep) Select(obj);
        _syncing = false;
        Dispatch();
    }

    private bool Matches(string text) => Filter.Length == 0 || text.Contains(Filter, StringComparison.OrdinalIgnoreCase);

    private TreeViewItem Node(object tag, string text, string icon, Color? swatch, double opacity = 1)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Opacity = opacity };
        header.Children.Add(Icons.Of(icon, 14));
        if (swatch is { } c) header.Children.Add(new Border { Width = 10, Height = 10, Background = new SolidColorBrush(c), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center }.Use(Border.BorderBrushProperty, "Border"));
        header.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        if (tag is Layer or Entity or EntityGroup)
        {
            var on = tag switch { Layer l => l.Visible, Entity e => e.Visible, _ => _ws.Drawing.GroupMembers((EntityGroup)tag).Any(e => e.Visible) };
            var eye = new Button { Content = Icons.Of(on ? "eye" : "eye.off", 14), Padding = new Thickness(3, 1), MinHeight = 0, MinWidth = 0 };
            eye.Classes.Add("subtle");
            ToolTip.SetTip(eye, on ? "Hide" : "Show");
            eye.Click += (_, e) => { _ws.ToggleVisible(new[] { tag }); e.Handled = true; };
            header.Children.Add(eye);
        }
        else if (tag is Part or Mop)
        {
            var check = new CheckBox { IsChecked = tag is Part p ? p.Enabled : ((Mop)tag).Enabled, MinHeight = 0, MinWidth = 0, Padding = new Thickness(0), Focusable = false };
            ToolTip.SetTip(check, "Include in machining");
            check.Click += (_, e) => { _ws.ToggleEnabled(new[] { tag }); e.Handled = true; };
            header.Children.Insert(0, check);
        }
        var item = new TreeViewItem { Header = header, Tag = tag, IsExpanded = Filter.Length > 0 || !_collapsed.Contains(tag) };
        item.Expanded += (_, e) => { if (e.Source == item) _collapsed.Remove(tag); };
        item.Collapsed += (_, e) => { if (e.Source == item) _collapsed.Add(tag); };
        return item;
    }

    private IEnumerable<TreeViewItem> AllItems(ItemsControl parent)
    {
        foreach (var child in parent.Items.OfType<TreeViewItem>())
        {
            yield return child;
            foreach (var sub in AllItems(child)) yield return sub;
        }
    }

    /// <summary>Selects the node of a model object (and expands its parents); false when it is not in the tree.</summary>
    public bool Select(object obj, bool clear = false)
    {
        var item = AllItems(this).FirstOrDefault(i => ReferenceEquals(i.Tag, obj));
        if (item is null) return false;
        if (clear) SelectedItems.Clear();
        for (var p = item.Parent as TreeViewItem; p is not null; p = p.Parent as TreeViewItem) p.IsExpanded = true;
        if (!SelectedItems.Contains(item)) SelectedItems.Add(item);
        item.BringIntoView();
        return true;
    }

    /// <summary>Stage switch: expands and scrolls to the Machining node, or back to the Drawing root.</summary>
    public void FocusSection(bool machining)
    {
        object target = machining ? _ws.Drawing.Machining : _ws.Drawing;
        var item = AllItems(this).FirstOrDefault(i => ReferenceEquals(i.Tag, target));
        if (item is null) return;
        _collapsed.Remove(target);
        item.IsExpanded = true;
        item.BringIntoView();
    }

    private void SyncFromWorkspace()
    {
        if (_syncing) return;
        _syncing = true;
        var wanted = new HashSet<Entity>(_ws.Selection);
        var others = SelectedObjects.Where(o => o is not Entity).ToList();
        SelectedItems.Clear();
        foreach (var e in wanted) Select(e);
        // A non-entity node stays selected only while no entity is.
        if (wanted.Count == 0) foreach (var o in others) Select(o);
        _syncing = false;
        Dispatch();
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        var objects = SelectedObjects.ToList();
        _syncing = true;
        _ws.Select(objects.OfType<Entity>().Concat(objects.OfType<EntityGroup>().SelectMany(_ws.Drawing.GroupMembers)).ToList());
        _syncing = false;
        Dispatch();
    }

    private void Dispatch()
    {
        var objects = SelectedObjects.ToList();
        NodeSelected?.Invoke(objects.Count == 1 ? objects[0] : null);
    }
}
