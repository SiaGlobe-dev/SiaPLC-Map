/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Windows.Input;
using System.Globalization;
using SiaPLC.Map.Models;
using SiaPLC.Map.Services;

namespace SiaPLC.Map.ViewModels;

/// <summary>Состояние редактора и все операции над документом. Никаких контролов Avalonia.</summary>
public sealed class MapViewModel
{
    private readonly List<string> _undo = new();
    private readonly List<string> _redo = new();
    private string? _gestureBefore;
    private string _statusText = "";
    private string? _statusKey;
    private object[] _statusArgs = Array.Empty<object>();

    public MapDocument Document { get; private set; }
    public HashSet<string> SelectedIds { get; } = new(StringComparer.Ordinal);
    public string? SelectedLinkId { get; private set; }
    public string? FilePath { get; private set; }
    public bool Dirty { get; private set; }
    public bool LinkMode { get; private set; }
    public string? PendingLinkSource { get; private set; }
    public string? PendingLinkSide { get; private set; }
    public int? PendingLinkPin { get; private set; }
    public double Zoom { get; private set; } = 0.72;
    public string Status => _statusKey is null ? _statusText : MapStrings.Instance.Format(_statusKey, _statusArgs);
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public MapNode? SingleNode => SelectedIds.Count == 1 ? Document.Nodes.FirstOrDefault(n => n.Id == SelectedIds.First()) : null;
    public MapLink? SingleLink => SelectedLinkId is null ? null : Document.Links.FirstOrDefault(l => l.Id == SelectedLinkId);

    public event Action? Changed;
    public event Action? SelectionChanged;
    public event Action? StructureChanged;
    public event Action? HistoryChanged;
    public event Action? LinkModeChanged;
    public event Action? StatusChanged;
    public event Action? RequestOpen;
    public event Action? RequestSaveAs;
    public event Action<string>? RequestExport;
    public event Action? RequestFit;

    public ICommand NewCommand { get; }
    public ICommand LoadSampleCommand { get; }
    public ICommand LoadWeatherCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAsCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand RedoCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand DuplicateCommand { get; }
    public ICommand GroupCommand { get; }
    public ICommand UngroupCommand { get; }
    public ICommand FrontCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand FitCommand { get; }
    public ICommand ZoomInCommand { get; }
    public ICommand ZoomOutCommand { get; }
    public ICommand ExportCommand { get; }

    public MapViewModel()
    {
        Document = SampleMaps.Blank();
        _statusKey = "status.ready";
        NewCommand = new RelayCommand(New);
        LoadSampleCommand = new RelayCommand(LoadSiaDesk);
        LoadWeatherCommand = new RelayCommand(LoadWeather);
        OpenCommand = new RelayCommand(() => RequestOpen?.Invoke());
        SaveCommand = new RelayCommand(() => { if (string.IsNullOrWhiteSpace(FilePath)) RequestSaveAs?.Invoke(); else SaveToPath(FilePath); });
        SaveAsCommand = new RelayCommand(() => RequestSaveAs?.Invoke());
        UndoCommand = new RelayCommand(Undo, () => CanUndo);
        RedoCommand = new RelayCommand(Redo, () => CanRedo);
        DeleteCommand = new RelayCommand(DeleteSelection);
        DuplicateCommand = new RelayCommand(Duplicate);
        GroupCommand = new RelayCommand(GroupSelection);
        UngroupCommand = new RelayCommand(UngroupSelection);
        FrontCommand = new RelayCommand(() => Reorder(true));
        BackCommand = new RelayCommand(() => Reorder(false));
        FitCommand = new RelayCommand(() => RequestFit?.Invoke());
        ZoomInCommand = new RelayCommand(() => SetZoom(ViewportMath.ZoomByWheel(Zoom, 1)));
        ZoomOutCommand = new RelayCommand(() => SetZoom(ViewportMath.ZoomByWheel(Zoom, -1)));
        ExportCommand = new RelayExportCommand(this);
    }

    public void SetStatus(string text) { _statusKey = null; _statusText = text; StatusChanged?.Invoke(); }
    public void SetStatusKey(string key, params object[] args) { _statusKey = key; _statusArgs = args; StatusChanged?.Invoke(); }
    public void Touch()
    {
        Dirty = true;
        Changed?.Invoke();
    }

    private string Snap() => MapStorage.Serialize(Document);
    private void NotifyStructure() { Changed?.Invoke(); StructureChanged?.Invoke(); HistoryChanged?.Invoke(); }

    public void BeginGesture() { if (_gestureBefore is null) _gestureBefore = Snap(); }
    public void EndGesture()
    {
        if (_gestureBefore is null) return;
        string before = _gestureBefore; _gestureBefore = null;
        if (before == Snap()) return;
        PushUndo(before);
        Dirty = true;
        HistoryChanged?.Invoke();
    }

    private void PushUndo(string before)
    {
        _undo.Add(before);
        if (_undo.Count > 80) _undo.RemoveAt(0);
        _redo.Clear();
    }

    private void Change(Action action)
    {
        if (_gestureBefore is not null) { action(); return; }
        string before = Snap();
        action();
        if (before == Snap()) return;
        PushUndo(before);
        Dirty = true;
        NotifyStructure();
    }

    private void Undo()
    {
        if (_gestureBefore is not null) EndGesture();
        if (_undo.Count == 0) return;
        _redo.Add(Snap());
        Restore(_undo[^1]); _undo.RemoveAt(_undo.Count - 1);
        Dirty = true; SetStatusKey("status.undo");
        ClearSelectionCore(); NotifyStructure(); SelectionChanged?.Invoke();
    }

    private void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Add(Snap());
        Restore(_redo[^1]); _redo.RemoveAt(_redo.Count - 1);
        Dirty = true; SetStatusKey("status.redo");
        ClearSelectionCore(); NotifyStructure(); SelectionChanged?.Invoke();
    }

    private void Restore(string json)
    {
        Document = MapStorage.Deserialize(json) ?? Document;
        SelectedIds.Clear(); SelectedLinkId = null; ClearPendingLink();
    }

    public void SetZoom(double z)
    {
        Zoom = Math.Clamp(z, ViewportMath.MinZoom, ViewportMath.MaxZoom);
        Changed?.Invoke();
        StatusChanged?.Invoke();
    }

    public void SetZoomSilent(double z) { Zoom = Math.Clamp(z, ViewportMath.MinZoom, ViewportMath.MaxZoom); Changed?.Invoke(); }

    /// <summary>Меняет размер листа с отменой; существующие блоки сохраняются и при уменьшении прижимаются внутрь.</summary>
    public void ResizeCanvas(double width, double height)
    {
        double w = Math.Clamp(width, CanvasFormats.MinWidth, CanvasFormats.MaxSide);
        double h = Math.Clamp(height, CanvasFormats.MinHeight, CanvasFormats.MaxSide);
        if (Math.Abs(Document.Width - w) < 0.0001 && Math.Abs(Document.Height - h) < 0.0001) return;
        BeginGesture();
        Document.Width = w;
        Document.Height = h;
        ClampNodesToCanvas();
        EndGesture();
        Touch();
        SetStatusKey("status.canvas_size", w, h);
    }

    /// <summary>После уменьшения листа возвращает все блоки в его видимые границы.</summary>
    public void ClampNodesToCanvas()
    {
        int moved = 0;
        foreach (var n in Document.Nodes)
        {
            double x = Math.Clamp(n.X, 0, Math.Max(0, Document.Width - n.W));
            double y = Math.Clamp(n.Y, 0, Math.Max(0, Document.Height - n.H));
            if (Math.Abs(x - n.X) > 0.001 || Math.Abs(y - n.Y) > 0.001) moved++;
            n.X = x; n.Y = y;
        }
        if (moved > 0) Logging.Write("clamp nodes: moved=" + moved + " sheet=" + Document.Width.ToString("0.#", CultureInfo.InvariantCulture) + "x" + Document.Height.ToString("0.#", CultureInfo.InvariantCulture));
    }

    public void New()
    {
        LoadDocument(SampleMaps.Blank(), null);
        SetStatusKey("status.new");
    }

    public bool IsCanvasEmpty => Document.Nodes.Count == 0 && Document.Links.Count == 0;

    /// <summary>Убирает все карточки и стрелки, сохраняя формат листа. Отменяется через Ctrl+Z.</summary>
    public bool ClearCanvas()
    {
        if (IsCanvasEmpty) { SetStatusKey("status.canvas_empty"); return false; }
        BeginGesture();
        Document.Nodes.Clear();
        Document.Links.Clear();
        SelectedIds.Clear(); SelectedLinkId = null; ClearPendingLink();
        if (LinkMode) { LinkMode = false; LinkModeChanged?.Invoke(); }
        EndGesture();
        SelectionChanged?.Invoke();
        NotifyStructure();
        SetStatusKey("status.canvas_cleared");
        return true;
    }

    public void LoadSiaDesk()
    {
        LoadDocument(SampleMaps.SiaDeskService(), null);
        SetStatusKey("status.sample");
    }

    public void LoadWeather()
    {
        LoadDocument(SampleMaps.SiaPlcWeather(), null);
        SetStatusKey("status.sample");
    }

    /// <summary>Большой редактируемый демо-холст 3000×2000 мм; не файл пользователя.</summary>
    public void LoadDemo()
    {
        LoadDocument(SampleMaps.DemoExample(), null);
        SetStatusKey("status.demo_loaded");
    }

    public void LoadDocument(MapDocument doc, string? path)
    {
        Document = doc; _undo.Clear(); _redo.Clear(); _gestureBefore = null; FilePath = path; Dirty = false;
        LinkMode = false; ClearPendingLink();
        ClearSelectionCore();
        LinkModeChanged?.Invoke(); NotifyStructure(); SelectionChanged?.Invoke();
    }

    public bool SaveToPath(string path)
    {
        try
        {
            EndGesture();
            MapStorage.Save(Document, path);
            FilePath = path; Dirty = false;
            SetStatusKey("status.saved", path);
            Logging.Write("saved: " + path);
            return true;
        }
        catch (Exception ex) { SetStatusKey("status.error", ex.Message); Logging.Write("save error: " + ex); return false; }
    }

    public bool OpenPath(string path)
    {
        try
        {
            var doc = MapStorage.Load(path);
            LoadDocument(doc, path);
            SetStatusKey("status.opened", path);
            Logging.Write("opened: " + path);
            return true;
        }
        catch (Exception ex) { SetStatusKey("status.error", ex.Message); Logging.Write("open error: " + ex); return false; }
    }

    public void ClearSelectionCore() { SelectedIds.Clear(); SelectedLinkId = null; }

    public void ClearSelection()
    {
        if (SelectedIds.Count == 0 && SelectedLinkId is null) return;
        ClearSelectionCore(); SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    public void SelectNode(string id, bool additive, bool toggle)
    {
        SelectedLinkId = null;
        if (!additive && !toggle) { SelectedIds.Clear(); SelectedIds.Add(id); }
        else if (toggle && SelectedIds.Contains(id)) SelectedIds.Remove(id);
        else SelectedIds.Add(id);
        SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    public void SelectLink(string id)
    {
        SelectedIds.Clear(); SelectedLinkId = id;
        SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    public void SelectMany(IEnumerable<string> ids)
    {
        SelectedIds.Clear(); SelectedLinkId = null;
        foreach (string id in ids) SelectedIds.Add(id);
        SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    public void SetLinkMode(bool on)
    {
        LinkMode = on; ClearPendingLink();
        LinkModeChanged?.Invoke();
        SetStatusKey(on ? "status.link" : "status.ready"); Changed?.Invoke();
    }

    private void ClearPendingLink() { PendingLinkSource = null; PendingLinkSide = null; PendingLinkPin = null; }

    /// <summary>Исходная карточка и, для FBD, конкретный круглый вывод на её стороне.</summary>
    public bool BeginLinkFrom(string id, string? side = null, int? pin = null)
    {
        var node = Document.Nodes.FirstOrDefault(n => n.Id == id);
        if (node is null) return false;
        if (side is not null && pin is not null && FbdSettings.IsFbdKind(node.Kind))
        {
            int count = side == "left" ? FbdSettings.LeftPins(node) : side == "right" ? FbdSettings.RightPins(node) : 0;
            if (pin < 0 || pin >= count) return false;
        }
        else { side = null; pin = null; }
        LinkMode = true; PendingLinkSource = id; PendingLinkSide = side; PendingLinkPin = pin;
        LinkModeChanged?.Invoke();
        SetStatusKey("status.link_target");
        Changed?.Invoke();
        return true;
    }

    public void LinkClick(string id, string? side = null, int? pin = null)
    {
        var target = Document.Nodes.FirstOrDefault(n => n.Id == id);
        if (target is null) return;
        if (side is not null && pin is not null && FbdSettings.IsFbdKind(target.Kind))
        {
            int count = side == "left" ? FbdSettings.LeftPins(target) : side == "right" ? FbdSettings.RightPins(target) : 0;
            if (pin < 0 || pin >= count) { side = null; pin = null; }
        }
        else { side = null; pin = null; }
        if (PendingLinkSource is null)
        {
            PendingLinkSource = id; PendingLinkSide = side; PendingLinkPin = pin;
            SetStatusKey("status.link_target"); Changed?.Invoke(); return;
        }
        if (PendingLinkSource == id) { SetStatusKey("status.link_same"); return; }
        string from = PendingLinkSource, to = id;
        string fromSide = PendingLinkSide ?? "auto", toSide = side ?? "auto";
        int? fromPin = PendingLinkPin, toPin = pin;
        ClearPendingLink();
        var existing = Document.Links.FirstOrDefault(l => l.From == from && l.To == to && l.FromSide == fromSide && l.ToSide == toSide && l.FromPin == fromPin && l.ToPin == toPin);
        if (existing is not null) { SelectLink(existing.Id); SetLinkMode(false); return; }
        string lid = UniqueId("l");
        Change(() => Document.Links.Add(new MapLink { Id = lid, From = from, To = to, FromSide = fromSide, ToSide = toSide, FromPin = fromPin, ToPin = toPin, Color = "orange", Style = "solid" }));
        LinkMode = false; LinkModeChanged?.Invoke();
        SelectLink(lid);
        SetStatusKey("status.link_done");
        Logging.Write("link created: " + from + (fromPin is null ? "" : "[" + fromSide + ":" + fromPin + "]") + " -> " + to + (toPin is null ? "" : "[" + toSide + ":" + toPin + "]"));
    }

    private string UniqueId(string prefix)
    {
        string id;
        do { id = prefix + Guid.NewGuid().ToString("N")[..6]; } while (Document.Nodes.Any(n => n.Id == id) || Document.Links.Any(l => l.Id == id));
        return id;
    }

    public MapNode AddNode(string kind, double x, double y)
    {
        var s = MapStrings.Instance;
        var n = new MapNode { Id = UniqueId("n"), Kind = kind, X = SnapValue(x), Y = SnapValue(y), Accent = "orange" };
        switch (kind)
        {
            case "container": n.W = 520; n.H = 330; n.Title = s.Get("palette.container_title"); break;
            case "heading": n.W = 500; n.H = 30; n.Title = s.Get("palette.heading_title"); break;
            case "chip": n.W = 180; n.H = 36; n.Title = s.Get("palette.default_title"); break;
            case "badge": n.W = 140; n.H = 34; n.Title = s.Get("palette.default_title"); break;
            case "note": n.W = 320; n.H = 70; n.Body = s.Get("palette.default_body"); n.Accent = "muted"; break;
            case "role": n.W = 300; n.H = 150; n.Title = s.Get("palette.default_title"); n.Body = s.Get("palette.default_body"); n.Footer = s.Get("app.mark"); break;
            case "stage": n.W = 260; n.H = 170; n.Title = s.Get("palette.default_title"); n.Body = s.Get("palette.default_body"); n.Footer = s.Get("app.mark"); break;
            case "arrow": n.W = 260; n.H = 64; n.Title = s.Get("palette.arrow_title"); n.Accent = "blue"; break;
            case "fbd": n.W = 220; n.H = 140; n.Title = s.Get("palette.fbd_title"); n.FbdLeftPins = FbdSettings.DefaultLeftPins; n.FbdRightPins = FbdSettings.DefaultRightPins; break;
            // Совместимость со старыми сохранёнными документами; в палитре этих типов больше нет.
            case "fbd-and": n.W = 180; n.H = 120; n.Title = s.Get("palette.fbd_and_title"); break;
            case "fbd-or": n.W = 180; n.H = 120; n.Title = s.Get("palette.fbd_or_title"); n.Accent = "blue"; break;
            case "fbd-not": n.W = 150; n.H = 120; n.Title = s.Get("palette.fbd_not_title"); n.Accent = "purple"; break;
            default: n.Kind = "card"; n.W = 280; n.H = 150; n.Title = s.Get("palette.default_title"); n.Body = s.Get("palette.default_body"); n.Footer = s.Get("app.mark"); break;
        }
        n.X = Math.Clamp(n.X, 0, Math.Max(0, Document.Width - n.W));
        n.Y = Math.Clamp(n.Y, 0, Math.Max(0, Document.Height - n.H));
        Change(() =>
        {
            Document.Nodes.Add(n);
            if (kind is not ("container" or "heading" or "note"))
            {
                var parent = Document.Nodes.Where(p => p.Kind == "container" && p.Id != n.Id)
                    .LastOrDefault(p => n.X + n.W / 2 >= p.X && n.X + n.W / 2 <= p.X + p.W && n.Y + n.H / 2 >= p.Y && n.Y + n.H / 2 <= p.Y + p.H);
                if (parent is not null) parent.Children.Add(n.Id);
            }
        });
        SelectNode(n.Id, false, false);
        return n;
    }

    public double SnapValue(double v)
    {
        int g = Math.Max(1, Document.Grid);
        return Document.Snap ? Math.Round(v / g) * g : Math.Round(v);
    }

    public HashSet<string> MoveClosure(IEnumerable<string> ids)
    {
        var all = new HashSet<string>(ids, StringComparer.Ordinal);
        var queue = new Queue<string>(all);
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            var n = Document.Nodes.FirstOrDefault(x => x.Id == current);
            if (n is null) continue;
            foreach (string c in n.Children) if (all.Add(c)) queue.Enqueue(c);
        }
        return all;
    }

    public void OffsetNode(string id, double dx, double dy)
    {
        var n = Document.Nodes.FirstOrDefault(x => x.Id == id);
        if (n is null) return;
        n.X = Math.Clamp(n.X + dx, 0, Math.Max(0, Document.Width - n.W));
        n.Y = Math.Clamp(n.Y + dy, 0, Math.Max(0, Document.Height - n.H));
        foreach (string c in n.Children) OffsetNode(c, dx, dy);
    }

    public void ResizeNode(MapNode n, double x, double y, double w, double h)
    {
        n.X = Math.Max(0, x); n.Y = Math.Max(0, y);
        n.W = Math.Max(n.Kind is "chip" or "badge" ? 60 : 80, w);
        n.H = Math.Max(n.Kind is "chip" or "badge" ? 26 : 32, h);
    }

    public void DeleteSelection() => Change(() =>
    {
        if (SelectedIds.Count == 0 && SelectedLinkId is not null)
        {
            Document.Links.RemoveAll(l => l.Id == SelectedLinkId);
            SelectedLinkId = null;
        }
        else if (SelectedIds.Count > 0)
        {
            var ids = new HashSet<string>(SelectedIds, StringComparer.Ordinal);
            Document.Nodes.RemoveAll(n => ids.Contains(n.Id));
            Document.Links.RemoveAll(l => ids.Contains(l.From) || ids.Contains(l.To));
            foreach (var n in Document.Nodes) n.Children.RemoveAll(ids.Contains);
            ids.Clear();
        }
        else return;
        SelectionChanged?.Invoke();
        SetStatusKey("status.delete");
    });

    public void Duplicate() => Change(() =>
    {
        if (SelectedIds.Count == 0) return;
        var ids = MoveClosure(SelectedIds);
        var map = ids.ToDictionary(id => id, _ => UniqueId("n"));
        var copies = new List<MapNode>();
        foreach (string id in ids)
        {
            var n = Document.Nodes.FirstOrDefault(x => x.Id == id);
            if (n is null) continue;
            var c = MapStorage.Clone(new MapDocument { Nodes = { n }, Links = new() }).Nodes[0];
            c.Id = map[id]; c.X += 24; c.Y += 24; c.Children = n.Children.Where(map.ContainsKey).Select(x => map[x]).ToList();
            copies.Add(c);
        }
        Document.Nodes.AddRange(copies);
        foreach (var l in Document.Links.ToList())
            if (map.ContainsKey(l.From) && map.ContainsKey(l.To))
                Document.Links.Add(new MapLink { Id = UniqueId("l"), From = map[l.From], To = map[l.To], Label = l.Label, Style = l.Style, Color = l.Color, FromSide = l.FromSide, ToSide = l.ToSide });
        SelectedIds.Clear(); SelectedLinkId = null;
        foreach (string id in map.Values) SelectedIds.Add(id);
        SelectionChanged?.Invoke();
        SetStatusKey("status.duplicate");
    });

    public void GroupSelection() => Change(() =>
    {
        var nodes = Document.Nodes.Where(n => SelectedIds.Contains(n.Id) && n.Kind != "container").ToList();
        if (nodes.Count == 0) return;
        double x = nodes.Min(n => n.X) - 28, y = nodes.Min(n => n.Y) - 28;
        double r = nodes.Max(n => n.X + n.W) + 28, b = nodes.Max(n => n.Y + n.H) + 28;
        var c = new MapNode { Id = UniqueId("n"), Kind = "container", X = Math.Max(0, x), Y = Math.Max(0, y), W = r - Math.Max(0, x), H = b - Math.Max(0, y), Title = MapStrings.Instance.Get("palette.container_title"), Accent = "orange" };
        foreach (var n in nodes) c.Children.Add(n.Id);
        foreach (var old in Document.Nodes) if (old.Kind == "container") old.Children.RemoveAll(c.Children.Contains);
        Document.Nodes.Insert(0, c);
        SelectedIds.Clear(); SelectedIds.Add(c.Id); SelectedLinkId = null;
        SelectionChanged?.Invoke();
        SetStatusKey("status.group");
    });

    public void UngroupSelection() => Change(() =>
    {
        var containers = Document.Nodes.Where(n => SelectedIds.Contains(n.Id) && n.Kind == "container").ToList();
        if (containers.Count == 0) return;
        var freed = new List<string>();
        foreach (var c in containers) { Document.Nodes.Remove(c); freed.AddRange(c.Children); }
        SelectedIds.Clear(); foreach (string id in freed) SelectedIds.Add(id); SelectedLinkId = null;
        SelectionChanged?.Invoke();
        SetStatusKey("status.ungroup");
    });

    private List<MapNode> TopSelected()
    {
        var all = MoveClosure(SelectedIds);
        var inSelectedParent = SelectedIds.SelectMany(id => Document.Nodes.FirstOrDefault(n => n.Id == id)?.Children ?? new List<string>()).ToHashSet();
        return Document.Nodes.Where(n => SelectedIds.Contains(n.Id) && !inSelectedParent.Contains(n.Id)).ToList();
    }

    public void Align(string mode) => Change(() =>
    {
        var ns = TopSelected(); if (ns.Count < 2) return;
        double left = ns.Min(n => n.X), right = ns.Max(n => n.X + n.W), top = ns.Min(n => n.Y), bottom = ns.Max(n => n.Y + n.H);
        foreach (var n in ns)
        {
            double dx = 0, dy = 0;
            switch (mode)
            {
                case "left": dx = left - n.X; break;
                case "right": dx = right - (n.X + n.W); break;
                case "center": dx = (left + right) / 2 - (n.X + n.W / 2); break;
                case "top": dy = top - n.Y; break;
                case "bottom": dy = bottom - (n.Y + n.H); break;
                case "middle": dy = (top + bottom) / 2 - (n.Y + n.H / 2); break;
            }
            if (dx != 0 || dy != 0) OffsetNode(n.Id, dx, dy);
        }
    });

    public void Distribute(string axis) => Change(() =>
    {
        var ns = TopSelected(); if (ns.Count < 3) return;
        if (axis == "h")
        {
            ns = ns.OrderBy(n => n.X + n.W / 2).ToList();
            double a = ns[0].X + ns[0].W / 2, b = ns[^1].X + ns[^1].W / 2, step = (b - a) / (ns.Count - 1);
            for (int i = 1; i < ns.Count - 1; i++) OffsetNode(ns[i].Id, a + step * i - (ns[i].X + ns[i].W / 2), 0);
        }
        else
        {
            ns = ns.OrderBy(n => n.Y + n.H / 2).ToList();
            double a = ns[0].Y + ns[0].H / 2, b = ns[^1].Y + ns[^1].H / 2, step = (b - a) / (ns.Count - 1);
            for (int i = 1; i < ns.Count - 1; i++) OffsetNode(ns[i].Id, 0, a + step * i - (ns[i].Y + ns[i].H / 2));
        }
    });

    public void Reorder(bool front) => Change(() =>
    {
        if (SelectedIds.Count == 0) return;
        var picked = Document.Nodes.Where(n => SelectedIds.Contains(n.Id)).ToList();
        Document.Nodes.RemoveAll(n => SelectedIds.Contains(n.Id));
        if (front) Document.Nodes.AddRange(picked); else Document.Nodes.InsertRange(0, picked);
    });

    public sealed class RelayExportCommand : ICommand
    {
        private readonly MapViewModel _vm;
        public RelayExportCommand(MapViewModel vm) => _vm = vm;
        public bool CanExecute(object? parameter) => true;
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public void Execute(object? parameter) { _vm.RequestExport?.Invoke((parameter as string ?? "png").ToLowerInvariant()); }
    }
}
