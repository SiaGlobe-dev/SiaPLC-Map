/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.Models;
using SiaPLC.Map.Rendering;
using SiaPLC.Map.Services;
using SiaPLC.Map.ViewModels;

namespace SiaPLC.Map.Views;

/// <summary>Холст с прямым манипулированием: выделение, перетаскивание, изменение размеров и стрелки.</summary>
public sealed class DiagramCanvas : Control
{
    private readonly MapViewModel _vm;
    private SiaThemeSpec _theme;
    private string _themeName;
    private string? _drag;
    private string? _anchorId;
    private Point _start;
    private bool _panning;
    private TopLevel? _panTop;
    private Point _panStart;
    private bool _dropTarget;
    private readonly Dictionary<string, (double x, double y)> _origins = new();
    private double _resizeW, _resizeH;

    public DiagramCanvas(MapViewModel vm, SiaThemeSpec theme, string themeName)
    {
        _vm = vm; _theme = theme; _themeName = themeName;
        Focusable = true; ClipToBounds = true; Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>Запрос прокрутки от панорамирования средней кнопкой. Обрабатывает EditorView.</summary>
    public event Action<Vector>? PanRequested;

    /// <summary>Подсветка холста во время перетаскивания блока из палитры.</summary>
    public void SetDropTarget(bool active)
    {
        if (_dropTarget == active) return;
        _dropTarget = active;
        InvalidateVisual();
    }

    public void SetTheme(SiaThemeSpec theme, string themeName) { _theme = theme; _themeName = themeName; InvalidateVisual(); }
    public new void InvalidateVisual() { base.InvalidateVisual(); }
    public void Refresh() { InvalidateMeasure(); InvalidateVisual(); }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(_vm.Document.Width * _vm.Zoom, _vm.Document.Height * _vm.Zoom);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        using (context.PushTransform(Matrix.CreateScale(_vm.Zoom, _vm.Zoom)))
            DiagramRenderer.Draw(context, _vm.Document, _theme, _themeName, _vm.SelectedIds, _vm.SelectedLinkId, true, true,
                _vm.LinkMode ? _vm.PendingLinkSource : null);
        // Рамка листа рисуется после фона документа и не масштабируется: всегда видна на границе.
        var page = new Rect(Bounds.Size);
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse(_theme.BorderBlock)), 1.5),
            new Rect(0.75, 0.75, Math.Max(0, page.Width - 1.5), Math.Max(0, page.Height - 1.5)));
        if (_dropTarget)
        {
            var accent = Color.Parse(_theme.Accent);
            context.DrawRectangle(new SolidColorBrush(Color.FromArgb(20, accent.R, accent.G, accent.B)), null, new Rect(Bounds.Size));
            context.DrawRectangle(null, new Pen(new SolidColorBrush(accent), 3), new Rect(1.5, 1.5, Math.Max(0, Bounds.Width - 3), Math.Max(0, Bounds.Height - 3)));
        }
    }

    public MapNode? HitNode(Point p)
    {
        // Сначала верхние немаленькие блоки, затем контейнеры (они рисуются под детьми).
        for (int i = _vm.Document.Nodes.Count - 1; i >= 0; i--)
        {
            var n = _vm.Document.Nodes[i];
            if (n.Kind != "container" && p.X >= n.X && p.X <= n.X + n.W && p.Y >= n.Y && p.Y <= n.Y + n.H) return n;
        }
        for (int i = _vm.Document.Nodes.Count - 1; i >= 0; i--)
        {
            var n = _vm.Document.Nodes[i];
            if (n.Kind == "container" && p.X >= n.X && p.X <= n.X + n.W && p.Y >= n.Y && p.Y <= n.Y + n.H) return n;
        }
        return null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pt = e.GetCurrentPoint(this);
        if (pt.Properties.IsMiddleButtonPressed)
        {
            Focus();
            _panning = true;
            _panTop = TopLevel.GetTopLevel(this);
            _panStart = _panTop is null ? pt.Position : e.GetPosition(_panTop);
            Cursor = new Cursor(StandardCursorType.SizeAll);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        if (!pt.Properties.IsLeftButtonPressed) return;
        Focus();
        Point p = pt.Position / _vm.Zoom;
        if (_vm.LinkMode)
        {
            var hitLink = HitNode(p);
            if (hitLink is not null)
            {
                var targetPin = DiagramRenderer.HitFbdPin(hitLink, p, Math.Max(8, 12 / _vm.Zoom));
                if (FbdSettings.IsFbdKind(hitLink.Kind) && targetPin is null) _vm.SetStatusKey("status.link_pin_required");
                else _vm.LinkClick(hitLink.Id, targetPin?.side, targetPin?.index);
            }
            else _vm.SetLinkMode(false);
            e.Handled = true;
            return;
        }

        var node = HitNode(p);
        var sourcePin = node is null ? null : DiagramRenderer.HitFbdPin(node, p, Math.Max(8, 12 / _vm.Zoom));
        // Круглая контактная площадка FBD — полноценный порт: один клик начинает стрелку от вывода.
        if (node is not null && FbdSettings.IsFbdKind(node.Kind) && sourcePin is not null && e.KeyModifiers == KeyModifiers.None)
        {
            _drag = null; _anchorId = null; _origins.Clear();
            _vm.SelectNode(node.Id, false, false);
            if (_vm.BeginLinkFrom(node.Id, sourcePin.Value.side, sourcePin.Value.index))
                Logging.Write("link source by pin: " + node.Id + " " + sourcePin.Value.side + ":" + sourcePin.Value.index);
            e.Handled = true;
            return;
        }

        var single = _vm.SingleNode;
        if (single is not null)
        {
            double grip = 15 / Math.Max(0.25, _vm.Zoom);
            if (p.X >= single.X + single.W - grip && p.X <= single.X + single.W + grip &&
                p.Y >= single.Y + single.H - grip && p.Y <= single.Y + single.H + grip)
            {
                _drag = "resize"; _anchorId = single.Id; _start = p; _resizeW = single.W; _resizeH = single.H;
                _vm.BeginGesture(); e.Pointer.Capture(this); e.Handled = true; return;
            }
        }
        if (node is not null)
        {
            // Двойной клик по карточке — начало стрелки. Второй клик по другому блоку её завершит.
            if (e.ClickCount == 2 && e.KeyModifiers == KeyModifiers.None)
            {
                _drag = null; _anchorId = null; _origins.Clear();
                if (FbdSettings.IsFbdKind(node.Kind)) _vm.SetStatusKey("status.link_pin_required");
                else if (_vm.BeginLinkFrom(node.Id)) Logging.Write("link source by double-click: " + node.Id);
                e.Handled = true;
                return;
            }
            bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (ctrl) _vm.SelectNode(node.Id, true, true);
            else if (shift) _vm.SelectNode(node.Id, true, false);
            else if (!_vm.SelectedIds.Contains(node.Id) || _vm.SelectedIds.Count == 1) _vm.SelectNode(node.Id, false, false);
            if (_vm.SelectedIds.Contains(node.Id))
            {
                _drag = "move"; _anchorId = node.Id; _start = p; _origins.Clear();
                foreach (string id in _vm.MoveClosure(_vm.SelectedIds))
                {
                    var n = _vm.Document.Nodes.FirstOrDefault(x => x.Id == id);
                    if (n is not null) _origins[id] = (n.X, n.Y);
                }
                _vm.BeginGesture(); e.Pointer.Capture(this);
            }
            e.Handled = true; return;
        }
        var (_, linkId) = DiagramRenderer.HitLink(_vm.Document, p, 10 / Math.Max(0.25, _vm.Zoom));
        if (linkId is not null) _vm.SelectLink(linkId); else _vm.ClearSelection();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_panning)
        {
            var top = _panTop ?? TopLevel.GetTopLevel(this);
            if (top is null) return;
            var now = e.GetPosition(top);
            var delta = now - _panStart;
            _panStart = now;
            if (delta.X != 0 || delta.Y != 0) PanRequested?.Invoke(delta);
            e.Handled = true;
            return;
        }
        if (_drag is null) return;
        Point p = e.GetPosition(this) / _vm.Zoom;
        bool changed = false;
        if (_drag == "move" && _anchorId is not null && _origins.TryGetValue(_anchorId, out var anchor))
        {
            double dx = p.X - _start.X, dy = p.Y - _start.Y;
            double snappedX = _vm.Document.Snap ? _vm.SnapValue(anchor.x + dx) - anchor.x : dx;
            double snappedY = _vm.Document.Snap ? _vm.SnapValue(anchor.y + dy) - anchor.y : dy;
            foreach (var kv in _origins)
            {
                var n = _vm.Document.Nodes.FirstOrDefault(x => x.Id == kv.Key);
                if (n is null) continue;
                double nextX = Math.Clamp(kv.Value.x + snappedX, 0, Math.Max(0, _vm.Document.Width - n.W));
                double nextY = Math.Clamp(kv.Value.y + snappedY, 0, Math.Max(0, _vm.Document.Height - n.H));
                if (n.X != nextX || n.Y != nextY) { n.X = nextX; n.Y = nextY; changed = true; }
            }
        }
        else if (_drag == "resize" && _anchorId is not null)
        {
            var n = _vm.Document.Nodes.FirstOrDefault(x => x.Id == _anchorId);
            if (n is null) return;
            double w = p.X - n.X, h = p.Y - n.Y;
            if (_vm.Document.Snap) { w = _vm.SnapValue(w); h = _vm.SnapValue(h); }
            double oldX = n.X, oldY = n.Y, oldW = n.W, oldH = n.H;
            _vm.ResizeNode(n, n.X, n.Y, w, h);
            changed = n.X != oldX || n.Y != oldY || n.W != oldW || n.H != oldH;
        }
        // Простое нажатие или дрожание мыши без фактического сдвига не делает схему изменённой.
        if (changed) _vm.Touch();
        e.Handled = true;
    }

    private void FinishDrag(PointerEventArgs? e)
    {
        if (_drag is null) return;
        _drag = null; _anchorId = null; _origins.Clear();
        _vm.EndGesture();
        if (e is not null) e.Pointer.Capture(null);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_panning)
        {
            _panning = false; _panTop = null;
            Cursor = new Cursor(StandardCursorType.Hand);
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }
        if (_drag is not null) { FinishDrag(e); e.Handled = true; }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_panning)
        {
            _panning = false; _panTop = null;
            Cursor = new Cursor(StandardCursorType.Hand);
        }
        FinishDrag(null);
    }
}
