// WHAT: The state of one open document for the application shell (ui-workspace.md): the drawing, its
// file, the undo history, the entity selection, the toolpaths generated for the MOPs, the message log
// and the loaded libraries. All UI actions go through it, so they are testable without a window.
// HOW: Document changes run through Do (an undoable command that marks the document dirty and raises
// Changed). Toolpaths are generated on demand (GenerateToolpaths) and are not undoable; any later
// document change leaves them in place until the next generation. Selection holds entities only; the
// tree selection of other nodes belongs to the UI. Messages are filtered by DiagnosticLevel at the
// time they are added: 0 errors only, 1 also warnings, 2 also statistics, 3 and 4 also information.
using CutSense.Core.Cam;
using CutSense.Core.Geometry;
using CutSense.Core.Io;
using CutSense.Core.Model;
using CutSense.Core.Post;
using CutSense.Core.Scripting;
using System.Text.Json;

namespace CutSense.Core.Session;

public enum Severity { Error, Warning, Info }

/// <summary>Toolpath of a MOP against the document content: none stored, stored at the current ContentRevision, or stored at an older one.</summary>
public enum ToolpathState { None, Current, Stale }

public sealed record Message(DateTime Time, Severity Severity, string Text, Mop? Mop = null);

public sealed class Workspace
{
    private readonly Func<DateTime> _clock;
    private readonly List<Entity> _selection = new();
    private readonly Dictionary<Mop, int> _toolpathRevisions = new();

    public Workspace(SystemFolder? system = null, Func<DateTime>? clock = null)
    {
        System = system;
        _clock = clock ?? (() => DateTime.Now);
        Libraries = LoadLibraries();
        Drawing = NewDrawing(Units.Mm);
    }

    public SystemFolder? System { get; }
    public Drawing Drawing { get; private set; }
    public string? FilePath { get; private set; }
    public bool Dirty { get; private set; }
    public UndoStack Undo { get; } = new();
    public GcodeLibraries Libraries { get; private set; }
    public Options Options { get; set; } = new();
    public Dictionary<Mop, Toolpath> Toolpaths { get; } = new();
    public List<Message> Messages { get; } = new();
    public int DiagnosticLevel { get; set; } = 1;
    public int Backups { get; set; } = 2;

    /// <summary>When true, edit commands bake transformations into the geometry instead of leaving a Transform matrix.</summary>
    public bool AutoApplyTransformations { get; set; } = true;

    /// <summary>Curve flattening tolerance for edit operations, scaled to the drawing units.</summary>
    public double Tolerance => Drawing.Units == Units.Inch ? 0.0005 : 0.01;

    /// <summary>Increases with every change of the document, selection excluded; views use it to refresh caches.</summary>
    public int Revision { get; private set; }

    /// <summary>Increases with changes that affect toolpaths or G-code; display toggles and toolpath generation leave it alone.</summary>
    public int ContentRevision { get; private set; }

    public IReadOnlyList<Entity> Selection => _selection;

    public event Action? Changed;
    public event Action? SelectionChanged;
    public event Action<Message>? MessageAdded;

    public string Title => (Drawing.Name == "" ? "Untitled" : Drawing.Name) + (Dirty ? " *" : "");

    // ------------------------------------------------------------------ files

    private Drawing NewDrawing(Units units)
    {
        var d = new Drawing { Units = units };
        d.ActiveLayer.Color = Options.DefaultLayerColor;
        d.Machining.AddPart();
        return d;
    }

    /// <summary>The drawing named by the Drawing Template option; null when unset or unreadable (a warning is logged).</summary>
    private Drawing? FromTemplate()
    {
        var path = Options.DrawingTemplate.Trim();
        if (path.Length == 0) return null;
        try
        {
            var d = DrawingFile.Load(path);
            d.Name = "";
            if (d.Machining.Parts.Count == 0) d.Machining.AddPart();
            return d;
        }
        catch (Exception e) when (e is IOException or FileFormatException or JsonException)
        {
            Log(Severity.Warning, $"Drawing template {path} not used: {e.Message}");
            return null;
        }
    }

    private GcodeLibraries LoadLibraries() => System is not null
        ? System.LoadLibraries()
        : new GcodeLibraries(ShippedLibraries.Presets(), ShippedLibraries.Tools(), DefaultPosts.Shipped());

    /// <summary>Re-reads every library and post processor from disk; unsaved library edits are dropped.</summary>
    public void ReloadLibraries()
    {
        Libraries = LoadLibraries();
        _modifiedLibraries.Clear();
        LibrariesChanged?.Invoke();
        Changed?.Invoke();
    }

    /// <summary>Re-reads the post processor definitions only (Tools - Reload post processors).</summary>
    public void ReloadPosts()
    {
        if (System is null) return;
        Libraries = Libraries with { Posts = PostFiles.LoadAll(System.Post) };
        LibrariesChanged?.Invoke();
    }

    /// <summary>Raised when a library, preset or tool was added, removed or edited.</summary>
    public event Action? LibrariesChanged;

    private readonly HashSet<object> _modifiedLibraries = new();

    public bool LibrariesModified => _modifiedLibraries.Count > 0;

    /// <summary>Remembers that a preset or tool library has unsaved edits (libraries are not undoable).</summary>
    public void MarkLibraryModified(object library)
    {
        _modifiedLibraries.Add(library);
        LibrariesChanged?.Invoke();
    }

    public PresetLibrary AddPresetLibrary(string name)
    {
        if (Libraries.Presets.Any(l => l.Name == name)) throw new ArgumentException($"Preset library '{name}' exists.");
        var lib = new PresetLibrary(name);
        Libraries = Libraries with { Presets = Libraries.Presets.Append(lib).ToList() };
        MarkLibraryModified(lib);
        return lib;
    }

    /// <summary>
    /// Save as preset: a new preset in `library` takes the MOP's own values and the MOP uses it; those values are
    /// then inherited from it. Undoable; the library is marked modified.
    /// </summary>
    public Preset SavePreset(Mop mop, PresetLibrary library, string name)
    {
        var preset = library.Add(name);
        library.Remove(preset);
        var oldPreset = mop.Preset;
        var oldProps = mop.Properties.Clone();
        Do($"Save preset {name}", () =>
        {
            library.Presets.Add(preset);
            MoveOwnToPreset(mop, preset);
            mop.Preset = name;
            MarkLibraryModified(library);
        }, () =>
        {
            library.Remove(preset);
            mop.Preset = oldPreset;
            mop.Properties = oldProps.Clone();
            MarkLibraryModified(library);
        });
        return preset;
    }

    /// <summary>Update preset: the MOP's own values are written into its preset and become inherited. Undoable.</summary>
    public void UpdatePreset(Mop mop)
    {
        var preset = Libraries.Presets.SelectMany(l => l.Presets.Select(p => (Library: l, Preset: p))).FirstOrDefault(x => x.Preset.Name == mop.Preset);
        if (preset.Preset is null) throw new InvalidOperationException(mop.Preset == "" ? "The MOP uses no preset." : $"Preset '{mop.Preset}' is not in a loaded library.");
        var oldPreset = preset.Preset.Properties.Clone();
        var oldProps = mop.Properties.Clone();
        Do($"Update preset {mop.Preset}", () =>
        {
            MoveOwnToPreset(mop, preset.Preset);
            MarkLibraryModified(preset.Library);
        }, () =>
        {
            preset.Preset.Properties = oldPreset.Clone();
            mop.Properties = oldProps.Clone();
            MarkLibraryModified(preset.Library);
        });
    }

    private static void MoveOwnToPreset(Mop mop, Preset preset)
    {
        foreach (var (name, slot) in mop.Properties.Slots.Where(s => s.Value.State == PropState.Value).ToList())
        {
            preset.Properties.SetValue(name, slot.Value!);
            mop.Properties.SetInherit(name);
            mop.Properties.SetCached(name, slot.Value);
        }
    }

    public ToolLibrary AddToolLibrary(string name)
    {
        if (Libraries.Tools.Any(l => l.Name == name)) throw new ArgumentException($"Tool library '{name}' exists.");
        var lib = new ToolLibrary(name);
        Libraries = Libraries with { Tools = Libraries.Tools.Append(lib).ToList() };
        MarkLibraryModified(lib);
        return lib;
    }

    /// <summary>Writes the libraries edited since the last save into the system folder; returns how many.</summary>
    public int SaveLibraries()
    {
        if (System is null) return 0;
        var count = 0;
        foreach (var lib in _modifiedLibraries)
        {
            if (lib is PresetLibrary s) LibraryFiles.Save(s, System.Presets, Backups);
            else if (lib is ToolLibrary t) LibraryFiles.Save(t, System.Tools, Backups);
            else continue;
            count++;
        }
        _modifiedLibraries.Clear();
        return count;
    }

    /// <summary>Starts an empty drawing, or a copy of the Drawing Template when one is set (its units win).</summary>
    public void New(Units units = Units.Mm)
    {
        Replace(FromTemplate() ?? NewDrawing(units), null);
        Dirty = false;
    }

    public void Open(string path)
    {
        var d = DrawingFile.Load(path);
        if (d.Name == "") d.Name = Path.GetFileNameWithoutExtension(path);
        Replace(d, path);
        Dirty = false;
    }

    /// <summary>Saves to `path`, or to the current file when null; a new path also renames the drawing.</summary>
    public void Save(string? path = null)
    {
        path ??= FilePath ?? throw new InvalidOperationException("The drawing has no file name yet.");
        if (path != FilePath) Drawing.Name = Path.GetFileNameWithoutExtension(path);
        foreach (var b in Drawing.AllEntities.OfType<BitmapEntity>()) b.Rebase(Path.GetDirectoryName(Path.GetFullPath(path)));
        DrawingFile.Save(Drawing, path, Backups);
        FilePath = path;
        Dirty = false;
        Changed?.Invoke();
    }

    /// <summary>Replaces the document by a drawing read from another format (DXF import).</summary>
    public void Adopt(Drawing drawing)
    {
        drawing.Machining.AddPart();
        Replace(drawing, null);
        Dirty = true;
    }

    private void Replace(Drawing drawing, string? path)
    {
        Drawing = drawing;
        FilePath = path;
        foreach (var b in drawing.AllEntities.OfType<BitmapEntity>()) b.BaseDirectory = path is null ? null : Path.GetDirectoryName(Path.GetFullPath(path));
        Undo.Clear();
        Toolpaths.Clear();
        _toolpathRevisions.Clear();
        _selection.Clear();
        RunScripts();
        Revision++;
        ContentRevision++;
        SelectionChanged?.Invoke();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ changes

    /// <summary>Runs an undoable command and marks the document changed.</summary>
    public void Do(string name, Action @do, Action undo, bool view = false)
    {
        Undo.Execute(name, @do, undo);
        if (view) TouchView();
        else Touch();
    }

    public void Set<T>(string name, Func<T> get, Action<T> set, T value) => Do($"Set {name}", () => set(value), RestoreTo(get(), set));

    /// <summary>Like <see cref="Set{T}"/> for display state: leaves <see cref="ContentRevision"/> alone.</summary>
    public void SetView<T>(string name, Func<T> get, Action<T> set, T value) => Do($"Set {name}", () => set(value), RestoreTo(get(), set), view: true);

    private static Action RestoreTo<T>(T old, Action<T> set) => () => set(old);

    public void UndoLast()
    {
        Undo.Undo();
        AfterUndo();
    }

    public void RedoLast()
    {
        Undo.Redo();
        AfterUndo();
    }

    private void AfterUndo()
    {
        _selection.RemoveAll(e => !Drawing.AllEntities.Contains(e));
        Touch();
        SelectionChanged?.Invoke();
    }

    /// <summary>For changes made outside Do (the caller has already mutated the document).</summary>
    public void Touch()
    {
        Dirty = true;
        Revision++;
        ContentRevision++;
        Changed?.Invoke();
    }

    /// <summary>For display-only changes (toggles): refreshes views without invalidating toolpaths or G-code.</summary>
    public void TouchView()
    {
        Dirty = true;
        Revision++;
        Changed?.Invoke();
    }

    /// <summary>False switches scripting off: nothing runs and the Script menu is hidden (cad-scripting.md).</summary>
    public bool ScriptingEnabled { get; set; } = true;

    /// <summary>Runs the script of `entity` and logs its print output and error; false on error (geometry kept).</summary>
    public bool RunScript(ScriptEntity entity)
    {
        if (!ScriptingEnabled) return false;
        return Report(ScriptRunner.Run(Drawing, entity), entity.Label);
    }

    /// <summary>Runs the script entities that execute on update (after a load or a change of a shared script).</summary>
    public void RunScripts()
    {
        foreach (var e in Drawing.AllEntities.OfType<ScriptEntity>().Where(e => e.ExecuteOnUpdate)) RunScript(e);
        Revision++;
        ContentRevision++;
    }

    /// <summary>Runs the selected script entities on demand (F5).</summary>
    public void RunSelectedScripts()
    {
        foreach (var s in Selection.OfType<ScriptEntity>().ToList()) RunScript(s);
        Touch();
    }

    /// <summary>Runs a script file against the drawing; the drawing is marked changed.</summary>
    public bool RunScriptFile(string path)
    {
        if (!ScriptingEnabled) return false;
        var ok = Report(ScriptRunner.RunFile(Drawing, path), Path.GetFileName(path));
        Touch();
        return ok;
    }

    private bool Report(ScriptResult result, string source)
    {
        foreach (var line in result.Output) Post(Severity.Info, $"{source}: {line}"); // print output is never filtered
        if (!result.Ok) Log(Severity.Error, $"{source}: {result.Error}");
        return result.Ok;
    }

    /// <summary>Adds a script entity with `text` and runs it.</summary>
    public ScriptEntity InsertScript(string text = DefaultScript)
    {
        var script = new ScriptEntity { Script = text };
        RunScript(script);
        AddEntity(script);
        Select(new[] { script });
        return script;
    }

    public const string DefaultScript = "// Add entities to Self.Entities, e.g. a circle:\nSelf.Entities.Add(new CircleEntity { Center = new Point3(0, 0, 0), Diameter = 10 });\n";

    /// <summary>Adds a bitmap entity linked to the image at `path` (relative to the drawing file when it has one).</summary>
    public BitmapEntity InsertBitmap(string path)
    {
        var bitmap = BitmapEntity.Create(Path.GetFullPath(path));
        bitmap.Rebase(FilePath is null ? null : Path.GetDirectoryName(Path.GetFullPath(FilePath)));
        AddEntity(bitmap);
        Select(new[] { bitmap });
        return bitmap;
    }

    /// <summary>Adds an NC File MOP reading the gcode file `path` and generates its toolpath.</summary>
    public Mop AddNcFileMop(string path)
    {
        var mop = AddMop(MopType.NcFile, Array.Empty<Entity>());
        mop.Properties.SetValue(MopProp.SourceFile, Path.GetFullPath(path));
        GenerateToolpaths(mop);
        return mop;
    }

    /// <summary>Toolpath To Geometry: the feed moves of the MOP's displayed toolpath become polylines of the active layer (one undo step); returns their number.</summary>
    public int ToolpathToGeometry(Mop mop)
    {
        if (!Toolpaths.TryGetValue(mop, out var path)) return 0;
        var layer = Drawing.ActiveLayer;
        var added = ToolpathGeometry.ToPolylines(path).Select(p =>
        {
            var e = new PolylineEntity();
            e.Shape.Points.AddRange(p.Points);
            e.Shape.Closed = p.Closed;
            return e;
        }).ToList();
        if (added.Count == 0) return 0;
        Do("Toolpath To Geometry", () => { foreach (var e in added) Drawing.AddEntity(e, layer); },
            () => { foreach (var e in added) layer.Entities.Remove(e); });
        Select(added);
        return added.Count;
    }

    public void AddEntity(Entity entity, Layer? layer = null)
    {
        layer ??= Drawing.ActiveLayer;
        Do($"Add {entity.TypeName}", () => Drawing.AddEntity(entity, layer), () => layer.Entities.Remove(entity));
    }

    /// <summary>Applies a ChangeSet as one undoable step.</summary>
    public void Apply(string name, ChangeSet cs)
    {
        if (cs.IsEmpty) return;
        var layer = cs.Layer ?? Drawing.ActiveLayer;
        LayerOf(cs.Replaced.Select(r => r.Old).Concat(cs.Removed));
        foreach (var (old, @new) in cs.Replaced)
        {
            @new.Id = old.Id;
            @new.GroupId = old.GroupId;
            @new.Visible = old.Visible;
        }
        var removed = cs.Removed.Select(e => (Entity: e, Layer: LayerOfEntity(e), Index: LayerOfEntity(e).Entities.IndexOf(e)))
            .OrderBy(x => x.Index).ToList();
        var before = _selection.ToList();
        var after = cs.Select ?? before.Select(e => cs.Replaced.Where(r => r.Old == e).Select(r => r.New).DefaultIfEmpty(e).First())
            .Where(e => !cs.Removed.Contains(e)).ToList();
        Do(name, () =>
        {
            foreach (var (old, @new) in cs.Replaced)
            {
                var l = LayerOfEntity(old);
                l.Entities[l.Entities.IndexOf(old)] = @new;
            }
            foreach (var x in removed) x.Layer.Entities.Remove(x.Entity);
            foreach (var e in cs.Added) Drawing.AddEntity(e, layer);
            SetSelection(after);
        }, () =>
        {
            SetSelection(before);
            foreach (var e in cs.Added) Drawing.RemoveEntity(e);
            foreach (var x in removed) x.Layer.Entities.Insert(Math.Min(x.Index, x.Layer.Entities.Count), x.Entity);
            foreach (var (old, @new) in cs.Replaced)
            {
                var l = LayerOfEntity(@new);
                l.Entities[l.Entities.IndexOf(@new)] = old;
            }
        });
    }

    private Layer LayerOfEntity(Entity e) =>
        Drawing.Layers.FirstOrDefault(l => l.Entities.Contains(e)) ?? throw new ArgumentException("Entity is not in this drawing.");

    private void LayerOf(IEnumerable<Entity> entities)
    {
        foreach (var e in entities) LayerOfEntity(e);
    }

    private void SetSelection(IEnumerable<Entity> entities)
    {
        _selection.Clear();
        _selection.AddRange(entities);
        SelectionChanged?.Invoke();
    }

    public void DeleteEntities(IEnumerable<Entity> entities)
    {
        var list = entities.Select(e => (Entity: e, Layer: Drawing.Layers.First(l => l.Entities.Contains(e)))).ToList();
        if (list.Count == 0) return;
        var indexes = list.Select(x => x.Layer.Entities.IndexOf(x.Entity)).ToList();
        Do("Delete", () =>
        {
            foreach (var (e, l) in list) l.Entities.Remove(e);
        }, () =>
        {
            for (var i = list.Count - 1; i >= 0; i--) list[i].Layer.Entities.Insert(Math.Min(indexes[i], list[i].Layer.Entities.Count), list[i].Entity);
        });
        _selection.RemoveAll(e => list.Any(x => x.Entity == e));
        SelectionChanged?.Invoke();
    }

    /// <summary>Adds a MOP of `type` to the active Part (creating a Part if needed) with the given source entities.</summary>
    public Mop AddMop(MopType type, IEnumerable<Entity> sources)
    {
        var machining = Drawing.Machining;
        var previous = machining.ActivePart;
        var part = previous ?? new Part($"Part{machining.Parts.Count + 1}");
        var mop = new Mop(type, $"{type}{machining.AllMops.Count(m => m.Type == type) + 1}");
        machining.Register(part);
        machining.Register(mop);
        var list = sources.ToList();
        var whole = list.Where(e => e.GroupId != 0).Select(e => e.GroupId).Distinct()
            .Where(g => Drawing.FindGroup(g) is { } group && Drawing.GroupMembers(group).All(list.Contains)).ToList();
        mop.GroupIds.AddRange(whole);
        mop.PrimitiveIds.AddRange(list.Where(e => !whole.Contains(e.GroupId)).Select(e => e.Id));
        if (type == MopType.Lathe) mop.Properties.SetValue(MopProp.WorkPlane, "XZ");
        ChooseInitialTool(part, mop);
        Do($"Add {type}", () =>
        {
            if (!machining.Parts.Contains(part)) machining.Parts.Add(part);
            machining.ActivePart = part;
            part.Mops.Add(mop);
        }, () =>
        {
            part.Mops.Remove(mop);
            if (previous is null) machining.Parts.Remove(part);
            machining.ActivePart = previous;
            Toolpaths.Remove(mop);
            _toolpathRevisions.Remove(mop);
        });
        return mop;
    }

    /// <summary>
    /// Replaces the source geometry of `mop` as one undo step. Groups whose members are all in `entities`
    /// are stored as group sources (so membership changes are followed), the rest as entity ids.
    /// </summary>
    public void SetMopSources(Mop mop, IEnumerable<Entity> entities)
    {
        var list = entities.ToList();
        var whole = list.Where(e => e.GroupId != 0).Select(e => e.GroupId).Distinct()
            .Where(g => Drawing.FindGroup(g) is { } group && Drawing.GroupMembers(group).All(list.Contains)).ToList();
        var ids = list.Where(e => !whole.Contains(e.GroupId)).Select(e => e.Id).ToList();
        var (oldIds, oldGroups) = (mop.PrimitiveIds.ToList(), mop.GroupIds.ToList());
        void Apply(List<int> primitives, List<int> groups)
        {
            mop.PrimitiveIds.Clear();
            mop.PrimitiveIds.AddRange(primitives);
            mop.GroupIds.Clear();
            mop.GroupIds.AddRange(groups);
        }
        Do("Set MOP geometry", () => Apply(ids, whole), () => Apply(oldIds, oldGroups));
    }

    /// <summary>Deletes layers (never the last one), Parts and MOPs as one undo step; other nodes are ignored.</summary>
    public void DeleteNodes(IEnumerable<object> nodes)
    {
        var list = nodes.ToList();
        var machining = Drawing.Machining;
        var mops = list.OfType<Mop>().Select(m => (Mop: m, Part: machining.Parts.FirstOrDefault(p => p.Mops.Contains(m)))).Where(x => x.Part is not null).ToList();
        var parts = list.OfType<Part>().Where(machining.Parts.Contains).ToList();
        var layers = list.OfType<Layer>().Where(Drawing.Layers.Contains).Take(Drawing.Layers.Count - 1).ToList();
        if (mops.Count + parts.Count + layers.Count == 0) return;
        var mopIndex = mops.Select(x => x.Part!.Mops.IndexOf(x.Mop)).ToList();
        var partIndex = parts.Select(p => machining.Parts.IndexOf(p)).ToList();
        var layerIndex = layers.Select(l => Drawing.Layers.IndexOf(l)).ToList();
        var active = Drawing.ActiveLayer;
        var activePart = machining.ActivePart;
        Do("Delete", () =>
        {
            foreach (var (mop, part) in mops) part!.Mops.Remove(mop);
            foreach (var part in parts) machining.Parts.Remove(part);
            if (activePart is not null && !machining.Parts.Contains(activePart)) machining.ActivePart = machining.Parts.FirstOrDefault();
            foreach (var layer in layers) Drawing.RemoveLayer(layer);
            _selection.RemoveAll(e => !Drawing.AllEntities.Contains(e));
        }, () =>
        {
            for (var i = layers.Count - 1; i >= 0; i--) Drawing.InsertLayer(layerIndex[i], layers[i]);
            Drawing.SetActiveLayer(active);
            for (var i = parts.Count - 1; i >= 0; i--) machining.Parts.Insert(partIndex[i], parts[i]);
            for (var i = mops.Count - 1; i >= 0; i--) mops[i].Part!.Mops.Insert(mopIndex[i], mops[i].Mop);
            machining.ActivePart = activePart;
        });
        SelectionChanged?.Invoke();
    }

    /// <summary>Hides/shows layers, entities (a group stands for its members): all take the opposite of the first one's state.</summary>
    public void ToggleVisible(IEnumerable<object> nodes)
    {
        var list = nodes.SelectMany(n => n is EntityGroup g ? Drawing.GroupMembers(g).Cast<object>() : new[] { n })
            .Where(n => n is Layer or Entity).Distinct().ToList();
        if (list.Count == 0) return;
        bool Get(object n) => n is Layer l ? l.Visible : ((Entity)n).Visible;
        void Apply(object n, bool v)
        {
            if (n is Layer l) l.Visible = v;
            else ((Entity)n).Visible = v;
        }
        var target = !Get(list[0]);
        var old = list.Select(Get).ToList();
        Do("Toggle visibility", () => list.ForEach(n => Apply(n, target)), () =>
        {
            for (var i = 0; i < list.Count; i++) Apply(list[i], old[i]);
        });
    }

    /// <summary>Includes/excludes Parts and MOPs in machining: all take the opposite of the first one's state.</summary>
    public void ToggleEnabled(IEnumerable<object> nodes)
    {
        var list = nodes.Where(n => n is Part or Mop).Distinct().ToList();
        if (list.Count == 0) return;
        bool Get(object n) => n is Part p ? p.Enabled : ((Mop)n).Enabled;
        void Apply(object n, bool v)
        {
            if (n is Part p) p.Enabled = v;
            else ((Mop)n).Enabled = v;
        }
        var target = !Get(list[0]);
        var old = list.Select(Get).ToList();
        Do("Toggle machining", () => list.ForEach(n => Apply(n, target)), () =>
        {
            for (var i = 0; i < list.Count; i++) Apply(list[i], old[i]);
        });
    }

    // ------------------------------------------------------------------ selection

    public void Select(IEnumerable<Entity> entities)
    {
        var list = entities.Distinct().ToList();
        if (list.SequenceEqual(_selection)) return;
        _selection.Clear();
        _selection.AddRange(list);
        SelectionChanged?.Invoke();
    }

    /// <summary>Selects the entities and every other member of their groups (what a click in the view does).</summary>
    public void SelectExpanded(IEnumerable<Entity> entities) => Select(GroupCommands.Expand(Drawing, entities));

    /// <summary>Adds or removes the entity together with the other members of its group.</summary>
    public void ToggleSelection(Entity entity)
    {
        var members = GroupCommands.Expand(Drawing, new[] { entity });
        if (_selection.Contains(entity)) _selection.RemoveAll(members.Contains);
        else _selection.AddRange(members.Where(m => !_selection.Contains(m)));
        SelectionChanged?.Invoke();
    }

    public void SelectAll(bool activeLayerOnly = false) =>
        Select((activeLayerOnly ? new[] { Drawing.ActiveLayer } : Drawing.Layers.ToArray())
            .Where(l => l.Visible && !l.Locked).SelectMany(l => l.Entities).Where(e => e.Visible));

    // ------------------------------------------------------------------ messages

    public void Log(Severity severity, string text, Mop? mop = null, int level = 0)
    {
        var shown = severity == Severity.Error ? 0 : severity == Severity.Warning ? 1 : Math.Max(level, 2);
        if (shown > DiagnosticLevel) return;
        Post(severity, text, mop);
    }

    private void Post(Severity severity, string text, Mop? mop = null)
    {
        var message = new Message(_clock(), severity, text, mop);
        Messages.Add(message);
        MessageAdded?.Invoke(message);
    }

    public void ClearMessages() => Messages.Clear();

    // ------------------------------------------------------------------ toolpaths and gcode

    public MopContext ContextFor(Part part, Mop mop) =>
        new(Drawing.Machining, part, mop, GcodeProducer.ResolvePresets(Libraries));

    /// <summary>A new MOP keeps the preset's tool when it fits the MOP type; otherwise it takes the first matching library tool.</summary>
    private void ChooseInitialTool(Part part, Mop mop)
    {
        var ctx = ContextFor(part, mop);
        var library = ToolsFor(ctx);
        if (ctx.ResolveTool(library).Entry is { } current && ToolFilter.Matches(mop.Type, current)) return;
        if (ToolFilter.First(mop.Type, library) is { } first) mop.Properties.SetValue(MopProp.ToolNumber, (double)first.Index);
    }

    public ToolLibrary? ToolsFor(MopContext ctx) => Libraries.Tools.FirstOrDefault(t => t.Name == ctx.ToolLibraryName(Drawing.Units));

    /// <summary>Extent of the Part's displayed toolpaths and the copy offsets of its Nesting.</summary>
    public (Box3 Extent, List<Point3> Offsets) NestLayout(Part part)
    {
        var extent = NestPlacement.Extent(part.Mops.Where(m => m.Enabled && Toolpaths.ContainsKey(m)).Select(m => Toolpaths[m]));
        return (extent, NestPlacement.Offsets(part.Nesting, Drawing, extent));
    }

    /// <summary>Nest To Point List: a new point list holding the current copy offsets of the Part; returns it.</summary>
    public PointListEntity? NestToPointList(Part part)
    {
        var (extent, offsets) = NestLayout(part);
        if (extent.IsEmpty) return null;
        var list = new PointListEntity();
        list.Points.AddRange(offsets);
        AddEntity(list);
        Select(new[] { list });
        return list;
    }

    /// <summary>Generates the toolpaths of all enabled MOPs, or of `only`; replaces the stored ones.</summary>
    public void GenerateToolpaths(Mop? only = null)
    {
        foreach (var part in Drawing.Machining.Parts)
            foreach (var mop in part.Mops)
            {
                if (only is null ? !(part.Enabled && mop.Enabled) : mop != only) continue;
                var ctx = ContextFor(part, mop);
                StoreToolpath(mop, ctx, MopToolpaths.Generate(Drawing, ctx, ToolsFor(ctx)));
            }
        Revision++;
        Changed?.Invoke();
    }

    /// <summary>State of the MOP's stored toolpath: none, current (stored at the current ContentRevision) or stale.</summary>
    public ToolpathState ToolpathStateFor(Mop mop) =>
        !Toolpaths.ContainsKey(mop) ? ToolpathState.None
        : _toolpathRevisions.TryGetValue(mop, out var rev) && rev == ContentRevision ? ToolpathState.Current
        : ToolpathState.Stale;

    /// <summary>The metrics of a toolpath under a MOP context; shared by the statistics text and the agent tools.</summary>
    public ToolpathMetrics MetricsFor(MopContext ctx, Toolpath path) =>
        ToolpathMetrics.Compute(path, ctx, Drawing.Units == Units.Inch ? 600 / 25.4 : 600.0);

    /// <summary>Keeps a generated toolpath and logs its warnings and statistics; returns the statistics line.</summary>
    public string StoreToolpath(Mop mop, MopContext ctx, Toolpath path)
    {
        Toolpaths[mop] = path;
        _toolpathRevisions[mop] = ContentRevision;
        foreach (var w in path.Warnings)
            Log(w.StartsWith("Error:", StringComparison.Ordinal) ? Severity.Error : Severity.Warning, w, mop);
        foreach (var i in path.Info) Log(Severity.Info, i, mop, 3);
        var statistics = Statistics(mop, ctx, path);
        Log(Severity.Info, statistics, mop, 2);
        return statistics;
    }

    /// <summary>Removes a library from the session (its file on disk stays until the libraries are reloaded).</summary>
    public void RemoveLibrary(object library)
    {
        Libraries = library switch
        {
            PresetLibrary s => Libraries with { Presets = Libraries.Presets.Where(l => l != s).ToList() },
            ToolLibrary t => Libraries with { Tools = Libraries.Tools.Where(l => l != t).ToList() },
            _ => Libraries,
        };
        _modifiedLibraries.Remove(library);
        LibrariesChanged?.Invoke();
    }

    private string Statistics(Mop mop, MopContext ctx, Toolpath path)
    {
        var metrics = MetricsFor(ctx, path);
        var unit = Drawing.Units == Units.Inch ? "in" : "mm";
        return $"{mop.Name}: toolpath length {metrics.CutLength:0.###} {unit}, machining time {Clock(metrics.CutMinutes!.Value)}, rapid time {Clock(metrics.RapidMinutes!.Value)}, total {Clock(metrics.TotalMinutes!.Value)}.";
    }

    private static string Clock(double minutes)
    {
        var t = TimeSpan.FromMinutes(minutes);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    /// <summary>Produces the gcode of the drawing, a Part or a MOP and logs its warnings.</summary>
    public PostResult ProduceGcode(Part? part = null, Mop? mop = null)
    {
        var result = GcodeProducer.Produce(Drawing, Libraries, _clock(), part, mop);
        foreach (var w in result.Warnings)
            Log(w.StartsWith("Error:", StringComparison.Ordinal) ? Severity.Error : Severity.Warning, w);
        return result;
    }
}
