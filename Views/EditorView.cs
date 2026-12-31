/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Contracts;
using SiaGlobe.UI.Kit.Icons;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.Models;
using SiaPLC.Map.Rendering;
using SiaPLC.Map.Services;
using SiaPLC.Map.ViewModels;

namespace SiaPLC.Map.Views;

/// <summary>Рабочее место: палитра, инструменты, холст, инспектор свойств и строка состояния.</summary>
public sealed class EditorView : Grid, IDisposable
{
    /// <summary>
    /// Запас рабочего поля вокруг листа. Он больше окна: ScrollViewer больше не упирает
    /// offset в край документа, поэтому колесо сохраняет точку под курсором в любом месте.
    /// </summary>
    private const double CanvasPadding = 8192;
    private readonly SiaUiRuntime _runtime;
    private readonly MapViewModel _vm;
    private readonly SiaThemeSpec _theme;
    private readonly string _themeName;
    private readonly bool _shown;
    private readonly DiagramCanvas _canvas;
    private readonly ScrollViewer _scroll;
    private readonly ScrollViewer _inspector;
    private readonly TextBlock _statusText;
    private readonly TextBlock _countText;
    private readonly TextBlock _zoomText;
    private readonly Button _undoButton;
    private readonly Button _redoButton;
    private readonly Button _demoButton;
    private readonly Button _clearButton;
    private readonly TextBlock _canvasSizeText;
    private readonly TextBox _pathBox;
    private readonly CanvasPresetStore _canvasPresets = new();
    private readonly MenuFlyout _canvasMenu = new();
    private Border? _paletteSelected;
    private TopLevel? _top;
    private bool _suppress;
    private int _inspectorGeneration;
    private int _numericPointerHolds;
    private bool _pendingInspectorRefresh;

    private IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private string S(string key) => MapStrings.Instance.Get(key);
    private string F(string key, params object[] args) => MapStrings.Instance.Format(key, args);

    public EditorView(SiaUiRuntime runtime, MapViewModel vm)
    {
        _runtime = runtime; _vm = vm;
        _theme = SiaThemeRuntime.Resolve(runtime.State.ThemeId);
        _themeName = _theme.DisplayName ?? _theme.Id;
        _shown = runtime.GetOptionValue(SiaBuiltInCommands.ShowSensitiveOptionId)?.GetValue<bool>() == true;
        Background = B(_theme.Bg);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // --- Верхняя лента: только глобальные команды, компактные штатные иконки ---
        var row1 = new WrapPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var toolbar = new Border
        {
            Background = B(_theme.PanelAlt), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 7), Child = row1,
        };
        AddTool(row1, "ICON-015", "cmd.new_tip", () => _ = NewWithConfirmationAsync());
        AddTool(row1, "ICON-014", "cmd.open_tip", () => _vm.OpenCommand.Execute(null));
        AddTool(row1, "ICON-042", "cmd.save_tip", () => _vm.SaveCommand.Execute(null));
        AddTool(row1, "ICON-043", "cmd.save_as_tip", () => _vm.SaveAsCommand.Execute(null));
        AddToolSeparator(row1);
        _undoButton = AddTool(row1, "ICON-044", "cmd.undo_tip", () => _vm.UndoCommand.Execute(null));
        _redoButton = AddTool(row1, "ICON-045", "cmd.redo_tip", () => _vm.RedoCommand.Execute(null));
        AddToolSeparator(row1);
        AddTool(row1, "ICON-020", "cmd.zoom_out_tip", () => _vm.ZoomOutCommand.Execute(null));
        AddTool(row1, "ICON-046", "cmd.fit_tip", () => _vm.FitCommand.Execute(null));
        AddTool(row1, "ICON-019", "cmd.zoom_in_tip", () => _vm.ZoomInCommand.Execute(null));
        var canvasButton = AddTool(row1, "ICON-032", "cmd.canvas_tip", null);
        canvasButton.Flyout = _canvasMenu;
        FillCanvasMenu();
        // Рядом с иконкой — текущий формат, чтобы настройка холста была видна без наведения.
        _canvasSizeText = new TextBlock { Foreground = B(_theme.Text), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        // Новый SiaIcon: уже привязанный к Content экземпляр нельзя переносить в StackPanel.
        var canvasIcon = new SiaIcon("ICON-032", 20, "FlTextBrush");
        canvasButton.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { canvasIcon, _canvasSizeText } };
        canvasButton.Width = double.NaN;
        canvasButton.MinWidth = 36;
        canvasButton.Padding = new Thickness(10, 7);
        AddToolSeparator(row1);
        var exportButton = AddTool(row1, "ICON-009", "cmd.export_tip", null);
        var exportMenu = new MenuFlyout();
        foreach (string fmt in ExportService.Formats)
        {
            string chosen = fmt;
            var item = new MenuItem { Header = S("cmd.export_" + chosen) };
            item.Click += (_, _) => { try { _vm.ExportCommand.Execute(chosen); } catch (Exception ex) { Error(ex); } };
            exportMenu.Items.Add(item);
        }
        exportButton.Flyout = exportMenu;
        AddToolSeparator(row1);
        _demoButton = new Button
        {
            Content = S("cmd.demo"), Height = 34, Padding = new Thickness(14, 6), Margin = new Thickness(0, 0, 6, 0),
            BorderThickness = new Thickness(1),
            FontSize = 13, FontWeight = FontWeight.Bold, VerticalContentAlignment = VerticalAlignment.Center,
        };
        // Штатная primary-кнопка Kit: в VECTRA-9 тёмная заливка и светлый текст вместо
        // одинаковых accent/accent_text, из-за которых надпись исчезала.
        _demoButton.Classes.Add("primary");
        ToolTip.SetTip(_demoButton, S("cmd.demo_tip"));
        _demoButton.Click += async (_, _) => await LoadDemoWithConfirmationAsync();
        row1.Children.Add(_demoButton);
        _clearButton = new Button
        {
            Content = S("cmd.clear_canvas"), Height = 34, Padding = new Thickness(12, 6), Margin = new Thickness(0, 0, 4, 0),
            Background = B(_theme.PanelAlt), Foreground = B(_theme.Alarm), BorderBrush = B(_theme.Alarm), BorderThickness = new Thickness(1.5),
            FontSize = 13, FontWeight = FontWeight.Bold, VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(_clearButton, S("cmd.clear_canvas_tip"));
        _clearButton.Click += async (_, _) => await ConfirmClearCanvasAsync();
        row1.Children.Add(_clearButton);
        SetRow(toolbar, 0); Children.Add(toolbar);

        // --- Полный путь к файлу схемы: отдельная строка сразу под верхней панелью ---
        var pathGrid = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) } } };
        var pathLabel = new TextBlock { Text = S("path.label"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        _pathBox = new TextBox
        {
            IsReadOnly = true, AcceptsReturn = false, TextWrapping = TextWrapping.NoWrap, MinHeight = 30, Height = 30,
            Padding = new Thickness(8, 4), FontSize = 12.5, FontFamily = new FontFamily(_theme.Monospace),
            Background = B(_theme.InputBg), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1), CaretBrush = B(_theme.Accent),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
        };
        SetColumn(_pathBox, 1); pathGrid.Children.Add(pathLabel); pathGrid.Children.Add(_pathBox);
        var pathBar = new Border { Background = B(_theme.PanelAlt), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(12, 4), Child = pathGrid };
        SetRow(pathBar, 1); Children.Add(pathBar);

        // --- Три рабочие колонки ---
        var work = new Grid();
        work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(215) });
        work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        work.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(305) });
        SetRow(work, 2); Children.Add(work);
        var palette = BuildPalette();
        SetColumn(palette, 0); work.Children.Add(palette);

        _canvas = new DiagramCanvas(_vm, _theme, _themeName) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        _canvas.PanRequested += PanCanvas;
        var canvasStage = new Border
        {
            Padding = new Thickness(CanvasPadding), Child = _canvas,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        _scroll = new ScrollViewer
        {
            // Рабочее поле — отдельная подложка темы; лист сохраняет свой цвет и читается как страница.
            Content = canvasStage, Background = B(_theme.LineStrong), HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0),
        };
        _scroll.AddHandler(InputElement.PointerWheelChangedEvent, OnCanvasWheel, RoutingStrategies.Tunnel, true);
        SetColumn(_scroll, 1); work.Children.Add(_scroll);
        _inspector = new ScrollViewer { Background = B(_theme.Panel), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        SetColumn(_inspector, 2); work.Children.Add(_inspector);

        // --- Строка состояния ---
        var statusBar = new Border
        {
            Background = B(_theme.PanelAlt), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(14, 6), Child = BuildStatusRow(),
        };
        _statusText = (TextBlock)((Grid)statusBar.Child!).Children[0];
        _countText = (TextBlock)((Grid)statusBar.Child!).Children[1];
        _zoomText = (TextBlock)((Grid)statusBar.Child!).Children[2];
        SetRow(statusBar, 3); Children.Add(statusBar);

        _vm.Changed += OnDocumentChanged;
        _vm.SelectionChanged += RebuildInspector;
        _vm.StructureChanged += RebuildInspector;
        _vm.HistoryChanged += UpdateHistory;
        _vm.StatusChanged += UpdateStatus;
        _vm.RequestOpen += OnRequestOpen;
        _vm.RequestSaveAs += OnRequestSaveAs;
        _vm.RequestExport += OnRequestExport;
        _vm.RequestFit += Fit;
        RebuildInspector();
        UpdateStatus();
        UpdateHistory();
    }

    private Grid BuildStatusRow()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(new TextBlock { Text = S("status.ready"), Foreground = B(_theme.Text), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        var count = new TextBlock { Text = "", Foreground = B(_theme.Muted), FontSize = 12, Margin = new Thickness(18, 0), VerticalAlignment = VerticalAlignment.Center };
        var zoom = new TextBlock { Text = "", Foreground = B(_theme.Muted), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        SetColumn(count, 1); SetColumn(zoom, 2); g.Children.Add(count); g.Children.Add(zoom);
        return g;
    }

    private void AddToParent(Panel parent, Control child) => parent.Children.Add(child);

    /// <summary>Компактная кнопка верхней ленты: только каноническая иконка Kit и локализованный tooltip.</summary>
    private Button AddTool(Panel parent, string iconId, string tipKey, Action? action)
    {
        var icon = new SiaIcon(iconId, 20, "FlTextBrush");
        var b = new Button
        {
            Content = icon, Width = 36, Height = 34, Padding = new Thickness(7), Margin = new Thickness(0, 0, 4, 0),
            Background = B(_theme.Panel), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(b, S(tipKey));
        if (action is not null) b.Click += (_, _) => { try { action(); } catch (Exception ex) { Error(ex); } };
        parent.Children.Add(b);
        return b;
    }

    private void AddToolSeparator(Panel parent)
    {
        parent.Children.Add(new Border
        {
            Width = 1, Height = 22, Margin = new Thickness(4, 6, 9, 6),
            Background = B(_theme.LineStrong), VerticalAlignment = VerticalAlignment.Center,
        });
    }

    private Button AddInspectorButton(Panel parent, string key, Action action)
    {
        var b = new Button
        {
            Content = S(key), Padding = new Thickness(12, 7), Margin = new Thickness(0, 6, 6, 0),
            Background = B(_theme.PanelAlt), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1), FontSize = 13,
        };
        b.Click += (_, _) => { try { action(); } catch (Exception ex) { Error(ex); } };
        parent.Children.Add(b);
        return b;
    }

    private ScrollViewer BuildPalette()
    {
        var panel = new StackPanel { Margin = new Thickness(14), Spacing = 7 };
        panel.Children.Add(new TextBlock { Text = S("palette.title"), Foreground = B(_theme.Text), FontSize = 19, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 2) });
        panel.Children.Add(new TextBlock { Text = S("palette.hint"), Foreground = B(_theme.Muted), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
        void AddCard(string kind)
        {
            var title = new TextBlock { Text = S("kind." + kind), Foreground = B(_theme.Text), FontSize = 14, FontWeight = FontWeight.SemiBold };
            var tip = new TextBlock { Text = S("kind." + kind + "_tip"), Foreground = B(_theme.Muted), FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            var stack = new StackPanel(); stack.Children.Add(title); stack.Children.Add(tip);
            // Border, а не Button: кнопка перехватывала PointerPressed и drag из списка не начинался.
            var b = new Border
            {
                Child = stack, Tag = kind, Padding = new Thickness(12, 8), Margin = new Thickness(0, 0, 0, 1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = B(_theme.Panel), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.Hand),
            };
            ToolTip.SetTip(b, S("kind." + kind + "_tip"));
            AttachPaletteDrag(b, kind);
            panel.Children.Add(b);
        }
        foreach (string kind in MapKinds.Blocks) AddCard(kind);
        panel.Children.Add(new TextBlock { Text = S("palette.elements_title"), Foreground = B(_theme.Text), FontSize = 17, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 12, 0, 2) });
        panel.Children.Add(new TextBlock { Text = S("palette.elements_hint"), Foreground = B(_theme.Muted), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        foreach (string kind in MapKinds.Elements) AddCard(kind);
        return new ScrollViewer { Background = B(_theme.Panel), Content = panel, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    /// <summary>
    /// Прямое перетаскивание с захватом указателя самой карточкой. Захваченный Border
    /// получает PointerMoved и PointerReleased даже над холстом и за пределами палитры —
    /// без системного DragDrop, виртуальных файлов и зависимости от дочерних кнопок.
    /// Одиночный клик и отпускание без движения не создают блок.
    /// </summary>
    private void AttachPaletteDrag(Border control, string kind)
    {
        Point start = default;
        bool pressed = false;
        bool dragging = false;

        void Reset()
        {
            pressed = false; dragging = false;
            control.Opacity = 1;
            control.Cursor = new Cursor(StandardCursorType.Hand);
            Cursor = new Cursor(StandardCursorType.Arrow);
            _canvas.SetDropTarget(false);
        }

        control.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;
            pressed = true; dragging = false; start = e.GetPosition(control);
            e.Pointer.Capture(control);
            SelectPalette(control, kind);
            e.Handled = true;
        };
        control.PointerMoved += (_, e) =>
        {
            if (!pressed) return;
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            {
                Reset();
                return;
            }
            var now = e.GetPosition(control);
            if (!dragging && Math.Abs(now.X - start.X) < 6 && Math.Abs(now.Y - start.Y) < 6) return;
            if (!dragging)
            {
                dragging = true;
                control.Opacity = 0.45;
                control.Cursor = new Cursor(StandardCursorType.SizeAll);
                Cursor = new Cursor(StandardCursorType.SizeAll);
                _vm.SetStatusKey("palette.drag_release");
                Logging.Write("palette drag started: " + kind);
            }
            _canvas.SetDropTarget(IsOverWorkArea(e.GetPosition(_scroll)));
            e.Handled = true;
        };
        control.PointerReleased += (_, e) =>
        {
            if (!pressed) return;
            bool dropped = dragging; pressed = false; dragging = false;
            // Координаты берём до отпускания захвата: цель сброса — вся видимая рабочая область.
            var p = e.GetPosition(_canvas);
            var q = e.GetPosition(_scroll);
            bool overWork = IsOverWorkArea(q);
            control.Opacity = 1;
            control.Cursor = new Cursor(StandardCursorType.Hand);
            Cursor = new Cursor(StandardCursorType.Arrow);
            _canvas.SetDropTarget(false);
            e.Pointer.Capture(null);
            e.Handled = true;
            if (!dropped) return;
            var sz = _canvas.Bounds;
            Logging.Write("palette drop: " + kind + " accepted=" + overWork + " canvas=" + p.X.ToString("0.#") + "," + p.Y.ToString("0.#") + " canvasSize=" + sz.Width.ToString("0.#") + "x" + sz.Height.ToString("0.#") + " workspace=" + q.X.ToString("0.#") + "," + q.Y.ToString("0.#"));
            if (overWork)
            {
                AddAt(kind, p.X / _vm.Zoom, p.Y / _vm.Zoom, true);
            }
            else
            {
                _vm.SetStatusKey("palette.hint");
            }
        };
        control.PointerCaptureLost += (_, _) => Reset();
    }

    /// <summary>Видимая рабочая область над холстом; пустое место вокруг документа тоже принимает блок.</summary>
    private bool IsOverWorkArea(Point workspacePoint)
    {
        double w = _scroll.Viewport.Width > 0 ? _scroll.Viewport.Width : _scroll.Bounds.Width;
        double h = _scroll.Viewport.Height > 0 ? _scroll.Viewport.Height : _scroll.Bounds.Height;
        return workspacePoint.X >= 0 && workspacePoint.Y >= 0 && workspacePoint.X <= w && workspacePoint.Y <= h;
    }

    /// <summary>Выделение карточки в палитре: акцентная рамка и фон, понятные без наведения.</summary>
    private void SelectPalette(Border control, string kind)
    {
        if (!ReferenceEquals(_paletteSelected, control))
        {
            if (_paletteSelected is not null)
            {
                _paletteSelected.Background = B(_theme.Panel);
                _paletteSelected.BorderBrush = B(_theme.Line);
                _paletteSelected.BorderThickness = new Thickness(1);
            }
            _paletteSelected = control;
            control.Background = B(_theme.PanelAlt);
            control.BorderBrush = B(_theme.Accent);
            control.BorderThickness = new Thickness(2);
        }
        _vm.SetStatusKey("palette.selected", S("kind." + kind));
    }

    /// <summary>Колесо мыши над холстом масштабирует вокруг точки под курсором.</summary>
    private void OnCanvasWheel(object? sender, PointerWheelEventArgs e)
    {
        if (Math.Abs(e.Delta.Y) < 0.001) return;
        double oldZoom = _vm.Zoom;
        double newZoom = ViewportMath.ZoomByWheel(oldZoom, e.Delta.Y);
        e.Handled = true;
        if (Math.Abs(newZoom - oldZoom) < 0.0001) return;

        var viewport = e.GetPosition(_scroll);
        // Дочитываем положение из уже назначенной камеры (zoom + offset), а не из
        // фактической раскладки: быстрые щелчки колеса успевают прийти до её завершения.
        var currentOffset = _scroll.Offset;
        double documentX = (viewport.X + currentOffset.X - CanvasPadding) / oldZoom;
        double documentY = (viewport.Y + currentOffset.Y - CanvasPadding) / oldZoom;
        double targetX = ViewportMath.ZoomAnchorOffset(documentX, newZoom, viewport.X, CanvasPadding);
        double targetY = ViewportMath.ZoomAnchorOffset(documentY, newZoom, viewport.Y, CanvasPadding);
        double contentWidth = _vm.Document.Width * newZoom + CanvasPadding * 2;
        double contentHeight = _vm.Document.Height * newZoom + CanvasPadding * 2;
        var nextOffset = new Vector(
            ViewportMath.ClampOffset(targetX, contentWidth, _scroll.Viewport.Width),
            ViewportMath.ClampOffset(targetY, contentHeight, _scroll.Viewport.Height));
        // Обе части камеры назначаем в одном обработчике, без отложенного кадра:
        // иначе Avalonia успевает нарисовать новый масштаб на старом offset — и лист дёргается.
        _vm.SetZoom(newZoom);
        _scroll.Offset = nextOffset;
    }

    /// <summary>Средняя кнопка мыши тянет видимую область холста, не меняя документ.</summary>
    private void PanCanvas(Vector delta)
    {
        _scroll.Offset = new Vector(
            ViewportMath.ClampOffset(_scroll.Offset.X - delta.X, _scroll.Extent.Width, _scroll.Viewport.Width),
            ViewportMath.ClampOffset(_scroll.Offset.Y - delta.Y, _scroll.Extent.Height, _scroll.Viewport.Height));
    }

    private void AddAt(string kind, double x, double y, bool center)
    {
        (double w, double h) = kind switch
        {
            "container" => (520d, 330d), "heading" => (500d, 30d), "chip" => (180d, 36d), "badge" => (140d, 34d),
            "note" => (320d, 70d), "role" => (300d, 150d), "stage" => (260d, 170d),
            "arrow" => (260d, 64d), "fbd" => (220d, 140d),
            "fbd-and" => (180d, 120d), "fbd-or" => (180d, 120d), "fbd-not" => (150d, 120d),
            _ => (280d, 150d),
        };
        _vm.AddNode(kind, (center ? x - w / 2 : x) + _vm.Document.Width * 0.12 * 0, (center ? y - h / 2 : y));
        _canvas.Focus();
        _vm.SetStatusKey("status.added", S("kind." + kind));
        UpdateCounts();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        if (_top is not null)
        {
            _top.AddHandler(InputElement.KeyDownEvent, OnTopKeyDown, RoutingStrategies.Tunnel, true);
        }
        Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_top is not null)
        {
            _top.RemoveHandler(InputElement.KeyDownEvent, OnTopKeyDown);
            _top = null;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void Fit()
    {
        double aw = _scroll.Viewport.Width > 10 ? _scroll.Viewport.Width : _scroll.Bounds.Width;
        double ah = _scroll.Viewport.Height > 10 ? _scroll.Viewport.Height : _scroll.Bounds.Height;
        if (aw <= 10 || ah <= 10) return;
        _vm.SetZoom(ViewportMath.FitZoom(_vm.Document.Width, _vm.Document.Height, aw, ah));
        _scroll.Offset = new Vector(
            ViewportMath.CenterOffset(_vm.Document.Width * _vm.Zoom, aw, CanvasPadding),
            ViewportMath.CenterOffset(_vm.Document.Height * _vm.Zoom, ah, CanvasPadding));
        Logging.Write("fit: zoom=" + _vm.Zoom.ToString("0.###", CultureInfo.InvariantCulture) + " sheet=" + _vm.Document.Width.ToString("0.#", CultureInfo.InvariantCulture)
            + "x" + _vm.Document.Height.ToString("0.#", CultureInfo.InvariantCulture));
    }

    /// <summary>Пресет формата меняет лист, вписывает его целиком и оставляет содержимое на месте.</summary>
    private void ApplyCanvasFormat(CanvasFormat format)
    {
        try
        {
            Logging.Write("canvas format: " + format.Id + " " + format.Width.ToString("0.##") + "x" + format.Height.ToString("0.##") + " mm");
            _vm.ResizeCanvas(format.Width, format.Height);
            _vm.SetStatusKey("status.canvas_ready", S(format.LabelKey));
            Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
        }
        catch (Exception ex) { Error(ex); }
    }

    private IEnumerable<CanvasFormat> AvailableCanvasFormats() => CanvasFormats.All.Concat(_canvasPresets.Saved);

    private string FormatLabel(CanvasFormat format) => format.IsUserPreset ? format.Name : S(format.LabelKey);

    /// <summary>Верхний список форматов содержит встроенные и сохранённые пользователем размеры.</summary>
    private void FillCanvasMenu()
    {
        _canvasMenu.Items.Clear();
        void AddItems(IEnumerable<CanvasFormat> formats)
        {
            foreach (CanvasFormat format in formats)
            {
                var chosen = format;
                var item = new MenuItem { Header = FormatLabel(chosen) };
                item.Click += (_, _) => ApplyCanvasFormat(chosen);
                _canvasMenu.Items.Add(item);
            }
        }
        AddItems(CanvasFormats.All);
        if (_canvasPresets.Saved.Count == 0) return;
        _canvasMenu.Items.Add(new Separator());
        _canvasMenu.Items.Add(new MenuItem { Header = S("cmd.canvas_saved"), IsEnabled = false });
        AddItems(_canvasPresets.Saved);
    }

    private void SaveCanvasPreset(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            _vm.SetStatusKey("status.preset_name_required");
            return;
        }
        try
        {
            var saved = _canvasPresets.Save(name, _vm.Document.Width, _vm.Document.Height);
            FillCanvasMenu();
            RebuildInspector();
            _vm.SetStatusKey("status.preset_saved", saved.Name, saved.Width, saved.Height);
            Logging.Write("canvas preset saved: " + saved.Name + " " + saved.Width.ToString("0.##") + "x" + saved.Height.ToString("0.##") + " mm");
        }
        catch (Exception ex)
        {
            Logging.Write("canvas preset save: " + ex.Message);
            _vm.SetStatusKey("status.preset_failed", ex.Message);
        }
    }

    private void DeleteCanvasPreset(CanvasFormat format)
    {
        if (!format.IsUserPreset) return;
        try
        {
            if (!_canvasPresets.Remove(format.Id)) return;
            FillCanvasMenu();
            RebuildInspector();
            _vm.SetStatusKey("status.preset_deleted", format.Name);
            Logging.Write("canvas preset deleted: " + format.Name);
        }
        catch (Exception ex) { Logging.Write("canvas preset delete: " + ex.Message); _vm.SetStatusKey("status.preset_failed", ex.Message); }
    }

    private void OnTopKeyDown(object? sender, KeyEventArgs e)
    {
        bool textFocus = e.Source is TextBox || e.Source is ComboBox;
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.S: _vm.SaveCommand.Execute(null); e.Handled = true; return;
                case Key.O: _vm.OpenCommand.Execute(null); e.Handled = true; return;
            }
            if (textFocus) return;
            switch (e.Key)
            {
                case Key.Z:
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) _vm.RedoCommand.Execute(null); else _vm.UndoCommand.Execute(null);
                    e.Handled = true; break;
                case Key.Y: _vm.RedoCommand.Execute(null); e.Handled = true; break;
                case Key.D: _vm.DuplicateCommand.Execute(null); e.Handled = true; break;
                case Key.G: if (!_vm.LinkMode) _vm.GroupCommand.Execute(null); e.Handled = true; break;
                case Key.A: if (!_vm.LinkMode) _vm.SelectMany(_vm.Document.Nodes.Select(n => n.Id)); e.Handled = true; break;
            }
            return;
        }
        if (textFocus) return;
        if (e.Key is Key.Delete or Key.Back) { _vm.DeleteCommand.Execute(null); e.Handled = true; }
        else if (e.Key == Key.Escape)
        {
            if (_vm.LinkMode) _vm.SetLinkMode(false); else _vm.ClearSelection();
            e.Handled = true;
        }
    }

    private void OnDocumentChanged()
    {
        _canvas.Refresh();
        UpdateCounts();
        UpdateStatus();
    }

    /// <summary>Пустой холст не предлагает очистку; индикатор изменений живёт в шапке Kit.</summary>
    private void UpdateToolState()
    {
        if (_clearButton is null) return;
        _clearButton.IsEnabled = !_vm.IsCanvasEmpty;
    }

    /// <summary>Полный путь к открытому или сохранённому файлу; для нового холста — честное состояние без файла.</summary>
    private void UpdatePathBar()
    {
        if (_pathBox is null) return;
        bool hasFile = !string.IsNullOrWhiteSpace(_vm.FilePath);
        _pathBox.Text = hasFile ? _vm.FilePath! : S("path.no_file");
        _pathBox.Foreground = B(hasFile ? _theme.Text : _theme.Muted);
        ToolTip.SetTip(_pathBox, _pathBox.Text);
    }

    private void UpdateCounts()
    {
        _countText.Text = F("status.counts", _vm.Document.Nodes.Count, _vm.Document.Links.Count);
        _zoomText.Text = F("status.zoom", (int)Math.Round(_vm.Zoom * 100));
        _canvasSizeText.Text = F("cmd.canvas_current", _vm.Document.Width, _vm.Document.Height);
    }

    private void UpdateHistory()
    {
        _undoButton.IsEnabled = _vm.CanUndo;
        _redoButton.IsEnabled = _vm.CanRedo;
        UpdateToolState();
        if (_vm.Dirty) _statusText.Text = _shown ? _vm.Status : MaskPath(_vm.Status);
    }

    private string MaskPath(string text)
    {
        if (string.IsNullOrEmpty(text) || _shown) return text;
        return Regex.Replace(text, @"[A-Za-z]:\\[^\r\n]*", S("status.path_hidden"));
    }

    private void UpdateStatus()
    {
        if (_statusText is null) return;
        _statusText.Text = MaskPath(_vm.Status);
        UpdateCounts();
        UpdateToolState();
        UpdatePathBar();
    }

    private void Error(Exception ex)
    {
        Logging.Write("ui error: " + ex);
        _vm.SetStatusKey("status.error", ex.Message);
    }

    private TextBlock SectionTitle(string text) => new() { Text = text, Foreground = B(_theme.Text), FontSize = 20, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 0, 0, 3) };
    private TextBlock Hint(string text) => new() { Text = text, Foreground = B(_theme.Muted), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };

    private void RebuildInspector()
    {
        if (_inspector is null) return;
        _inspectorGeneration++;
        _suppress = true;
        try
        {
            var panel = new StackPanel { Margin = new Thickness(18, 14, 18, 24), Spacing = 2 };
            panel.Children.Add(new TextBlock { Text = S("inspector.title"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            var node = _vm.SingleNode;
            var link = _vm.SingleLink;
            if (node is not null) BuildNodeInspector(panel, node);
            else if (link is not null) BuildLinkInspector(panel, link);
            else if (_vm.SelectedIds.Count > 1) BuildMultiInspector(panel);
            else BuildDocumentInspector(panel);
            _inspector.Content = panel;
        }
        catch (Exception ex) { Logging.Write("inspector: " + ex); }
        finally { _suppress = false; }
    }

    private void AddField(Panel panel, string labelKey, Control field)
    {
        panel.Children.Add(new TextBlock { Text = S(labelKey), Foreground = B(_theme.Muted), FontSize = 11, Margin = new Thickness(0, 8, 0, 3) });
        panel.Children.Add(field);
    }

    private TextBox MakeBox(string value, bool multi = false)
    {
        return new TextBox
        {
            Text = value ?? "", AcceptsReturn = multi, TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multi ? 74 : 34, MaxHeight = multi ? 160 : double.PositiveInfinity,
            FontSize = multi ? 13.5 : 14, Padding = new Thickness(8, 5),
            Background = B(_theme.InputBg), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
            CaretBrush = B(_theme.Accent),
        };
    }

    private void BindText(TextBox box, Action<string> apply, bool numeric = false)
    {
        // Avalonia может прислать TextChanged при подключении/отключении поля уже после сборки новой
        // панели свойств. Старое значение размера не должно попасть в только что открытый документ.
        int generation = _inspectorGeneration;
        bool editing = false;
        box.GotFocus += (_, _) => { if (generation != _inspectorGeneration) return; editing = true; _vm.BeginGesture(); };
        box.LostFocus += (_, _) =>
        {
            if (!editing) return;
            editing = false;
            if (generation == _inspectorGeneration) _vm.EndGesture();
        };
        box.TextChanged += (_, _) =>
        {
            if (_suppress || !editing || generation != _inspectorGeneration) return;
            string s = box.Text ?? "";
            if (numeric)
            {
                if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return;
                apply(v.ToString(CultureInfo.InvariantCulture)); _vm.Touch();
            }
            else { apply(s); _vm.Touch(); }
        };
    }

    private void AddStringField(Panel panel, string labelKey, string value, Action<string> apply, bool multi = false)
    {
        var b = MakeBox(value, multi); BindText(b, apply); AddField(panel, labelKey, b);
    }

    /// <summary>Числовое свойство с единым стандартом: кнопки − и + вокруг текущего значения.</summary>
    private void AddNumberStepper(Panel panel, string labelKey, double value, double min, double max, double step, string suffix, Action<double> apply)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddField(panel, labelKey, row);
        double current = Math.Clamp(value, min, max);
        Button MakeButton(string glyph, string tipKey, Action onClick)
        {
            var b = new Button
            {
                Content = glyph, Width = 36, Height = 34, Padding = new Thickness(0), FontSize = 19, FontWeight = FontWeight.SemiBold,
                Background = B(_theme.PanelAlt), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(b, S(tipKey));
            AttachAutoRepeat(b, onClick);
            row.Children.Add(b);
            return b;
        }

        TextBlock? valueText = null;
        Button? minus = null, plus = null;
        void Refresh()
        {
            if (valueText is not null) valueText.Text = current.ToString("0.##", CultureInfo.InvariantCulture) + suffix;
            if (minus is not null) minus.IsEnabled = current > min + 0.0001;
            if (plus is not null) plus.IsEnabled = current < max - 0.0001;
        }
        void Step(double delta)
        {
            double next = Math.Clamp(current + delta, min, max);
            if (Math.Abs(next - current) < 0.0001) return;
            _vm.BeginGesture();
            current = next;
            apply(current);
            _vm.EndGesture();
            _vm.Touch();
            Refresh();
        }

        minus = MakeButton("−", "field.number_smaller", () => Step(-step));
        valueText = new TextBlock
        {
            Text = current.ToString("0.##", CultureInfo.InvariantCulture) + suffix, MinWidth = 82, TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Foreground = B(_theme.Text), FontSize = 14, FontWeight = FontWeight.SemiBold,
        };
        row.Children.Add(valueText);
        plus = MakeButton("+", "field.number_larger", () => Step(step));
        Refresh();
    }

    /// <summary>
    /// Краткое нажатие — один шаг. Удержание сначала ждёт, затем повторяет шаг всё быстрее.
    /// Обычный Click остаётся для клавиатуры; после указателя его не выполняем второй раз.
    /// </summary>
    private void AttachAutoRepeat(Button button, Action action)
    {
        bool held = false, pointerGesture = false;
        int repeats = 0;
        DispatcherTimer? timer = null;
        void Fire() { try { action(); } catch (Exception ex) { Error(ex); } }
        void StopHold()
        {
            if (timer is not null) { timer.Stop(); timer = null; }
            if (!held) return;
            if (repeats > 0) Logging.Write("stepper hold " + button.Content + ": stopped after " + (repeats + 1) + " steps");
            held = false;
            EndNumericHold();
        }
        button.Click += (_, _) =>
        {
            // Click от указателя уже обработан на PointerPressed; пропускаем его независимо
            // от порядка, в котором Avalonia поднимает Released и Click внутри Button.
            if (pointerGesture) { pointerGesture = false; return; }
            Fire();
        };
        // Button сам обрабатывает PointerPressed, поэтому обычная подписка до автоповтора не доходит.
        // Туннельный обработчик срабатывает раньше кнопки и всегда получает нажатие и отпускание.
        button.AddHandler(InputElement.PointerPressedEvent, new EventHandler<PointerPressedEventArgs>((_, e) =>
        {
            if (!button.IsEnabled || !e.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
            pointerGesture = true;
            repeats = 0;
            if (!held) { held = true; BeginNumericHold(); }
            Fire();
            timer?.Stop();
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(HoldRepeat.InitialDelayMs) };
            timer.Tick += (_, _) =>
            {
                if (!held) { timer?.Stop(); return; }
                repeats++;
                if (repeats == 1) Logging.Write("stepper hold " + button.Content + ": auto-repeat started");
                Fire();
                if (!button.IsEnabled) { StopHold(); pointerGesture = false; return; }
                if (timer is not null) timer.Interval = TimeSpan.FromMilliseconds(HoldRepeat.IntervalAfter(repeats));
            };
            timer.Start();
        }), RoutingStrategies.Tunnel, true);
        button.AddHandler(InputElement.PointerReleasedEvent, new EventHandler<PointerReleasedEventArgs>((_, _) =>
        {
            if (!held) return;
            StopHold();
            // Если Click ещё не пришёл, он увидит pointerGesture=true и будет пропущен.
            // После завершения события снова разрешаем обычный клавиатурный Click.
            Dispatcher.UIThread.Post(() => pointerGesture = false, DispatcherPriority.Background);
        }), RoutingStrategies.Tunnel, true);
        button.PointerCaptureLost += (_, _) =>
        {
            if (held) StopHold();
            Dispatcher.UIThread.Post(() => pointerGesture = false, DispatcherPriority.Background);
        };
    }

    private void BeginNumericHold() => _numericPointerHolds++;

    /// <summary>Во время удержания не заменяем панель: иначе кнопка исчезнет под курсором и повтор оборвётся.</summary>
    private void EndNumericHold()
    {
        if (_numericPointerHolds > 0) _numericPointerHolds--;
        if (_numericPointerHolds == 0) FlushInspectorRefresh();
    }

    private void ScheduleInspectorRefresh()
    {
        _pendingInspectorRefresh = true;
        if (_numericPointerHolds == 0) FlushInspectorRefresh();
    }

    private void FlushInspectorRefresh()
    {
        if (!_pendingInspectorRefresh) return;
        _pendingInspectorRefresh = false;
        Dispatcher.UIThread.Post(RebuildInspector, DispatcherPriority.Background);
    }

    private void AddChoice(Panel panel, string labelKey, string current, string prefix, string[] keys, Action<string> apply)
    {
        var cb = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Background = B(_theme.InputBg), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1), FontSize = 13 };
        int generation = _inspectorGeneration;
        bool armed = false;
        cb.GotFocus += (_, _) => armed = true;
        cb.PointerPressed += (_, _) => armed = true;
        ComboBoxItem? selected = null;
        foreach (string key in keys)
        {
            var item = new ComboBoxItem { Content = S(prefix + key), Tag = key, Foreground = B(_theme.Text) };
            cb.Items.Add(item);
            if (key == current) selected = item;
        }
        cb.SelectedItem = selected ?? (cb.ItemCount > 0 ? cb.Items[0] : null);
        cb.SelectionChanged += (_, _) =>
        {
            if (_suppress || !armed || generation != _inspectorGeneration || cb.SelectedItem is not ComboBoxItem item || item.Tag is not string key) return;
            _vm.BeginGesture();
            try { apply(key); } catch (Exception ex) { Error(ex); }
            _vm.EndGesture(); _vm.Touch();
        };
        AddField(panel, labelKey, cb);
    }

    private void BuildNodeInspector(StackPanel panel, MapNode n)
    {
        panel.Children.Add(SectionTitle(S("kind." + n.Kind)));
        panel.Children.Add(Hint(n.Id));
        // Главные действия сразу под заголовком: не нужно прокручивать свойства вниз.
        panel.Children.Add(new TextBlock { Text = S("inspector.actions"), Foreground = B(_theme.Muted), FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        AddInspectorButton(actions, "cmd.duplicate", () => _vm.DuplicateCommand.Execute(null));
        AddInspectorButton(actions, "cmd.delete", () => _vm.DeleteCommand.Execute(null));
        AddInspectorButton(actions, "cmd.front", () => _vm.FrontCommand.Execute(null));
        AddInspectorButton(actions, "cmd.back", () => _vm.BackCommand.Execute(null));
        if (n.Kind == "container") AddInspectorButton(actions, "cmd.ungroup", () => _vm.UngroupCommand.Execute(null));
        panel.Children.Add(actions);
        bool isFbd = n.Kind is "fbd" or "fbd-and" or "fbd-or" or "fbd-not";
        if (n.Kind != "note" && n.Kind != "badge")
            AddStringField(panel, isFbd ? "field.fbd_name" : "field.title", n.Title, v => n.Title = v, false);
        if (isFbd) BuildFbdInspector(panel, n);
        if (n.Kind is "card" or "stage" or "role" or "note")
            AddStringField(panel, "field.body", n.Body, v => n.Body = v, true);
        if (n.Kind is "card" or "stage" or "role")
            AddStringField(panel, "field.footer", n.Footer, v => n.Footer = v);
        if (n.Kind is "container" or "card" or "stage" or "role")
            AddStringField(panel, "field.badge", n.Badge, v => n.Badge = v);
        AddChoice(panel, "field.accent", n.Accent, "accent.", MapKinds.Accents, v => n.Accent = v);
        if (n.Kind != "note")
            AddFontSizeStepper(panel, "field.title_size", FontSizing.EffectiveTitle(n), FontSizing.MinSize, FontSizing.TitleMax,
                v =>
                {
                    n.TitleSize = Math.Clamp(v, FontSizing.MinSize, FontSizing.TitleMax);
                    if (isFbd && n.FbdTitleOffsetY is not null)
                    {
                        n.FbdTitleOffsetY = FbdSettings.ClampTitleOffset(n, n.FbdTitleOffsetY.Value);
                        ScheduleInspectorRefresh();
                    }
                });
        if (n.Kind is "card" or "stage" or "role" or "note")
            AddFontSizeStepper(panel, "field.body_size", FontSizing.EffectiveBody(n), FontSizing.MinSize, FontSizing.BodyMax,
                v => n.BodySize = Math.Clamp(v, FontSizing.MinSize, FontSizing.BodyMax));
        if (n.Kind is "card" or "stage" or "role" or "container")
            AddFontSizeStepper(panel, n.Kind == "container" ? "field.badge_size" : "field.label_size", FontSizing.EffectiveLabel(n), FontSizing.MinSize, FontSizing.LabelMax,
                v => n.LabelSize = Math.Clamp(v, FontSizing.MinSize, FontSizing.LabelMax));
    }

    /// <summary>Свойства универсальной FBD-карточки: название уже выше, здесь выводы, подписи и размер.</summary>
    private void BuildFbdInspector(StackPanel panel, MapNode n)
    {
        panel.Children.Add(new TextBlock { Text = S("inspector.fbd"), Foreground = B(_theme.Text), FontSize = 13, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 0) });
        panel.Children.Add(Hint(S("inspector.fbd_hint")));
        // Шаг и радиус меняют допустимые пределы друг друга и высоты: после клика обновляем панель.
        void GeometryChanged()
        {
            if (n.FbdPinSpacing is not null) n.FbdPinSpacing = FbdSettings.ClampPinSpacing(n, n.FbdPinSpacing.Value);
            ScheduleInspectorRefresh();
        }
        AddNumberStepper(panel, "field.fbd_left_pins", FbdSettings.LeftPins(n), 0, FbdSettings.MaxPins, 1, "", v => { n.FbdLeftPins = (int)Math.Round(v); GeometryChanged(); });
        AddNumberStepper(panel, "field.fbd_right_pins", FbdSettings.RightPins(n), 0, FbdSettings.MaxPins, 1, "", v => { n.FbdRightPins = (int)Math.Round(v); GeometryChanged(); });
        AddNumberStepper(panel, "field.fbd_pin_radius", FbdSettings.PinRadius(n), FbdSettings.MinPinRadius, FbdSettings.MaxPinRadius, 1, " мм", v => { n.FbdPinRadius = Math.Round(v); GeometryChanged(); });
        AddNumberStepper(panel, "field.fbd_pin_spacing", FbdSettings.PinSpacing(n), FbdSettings.MinPinSpacing(n), FbdSettings.MaxPinSpacing(n), 1, " мм", v => { n.FbdPinSpacing = FbdSettings.ClampPinSpacing(n, Math.Round(v)); GeometryChanged(); });
        AddFontSizeStepper(panel, "field.fbd_label_size", FontSizing.EffectiveLabel(n), FontSizing.MinSize, FontSizing.LabelMax,
            v => n.LabelSize = Math.Clamp(v, FontSizing.MinSize, FontSizing.LabelMax));
        double titleLimit = FbdSettings.MaxTitleOffset(n);
        AddNumberStepper(panel, "field.fbd_title_offset_y", FbdSettings.TitleOffsetY(n), -titleLimit, titleLimit, 1, " мм",
            v => n.FbdTitleOffsetY = Math.Round(v));
        panel.Children.Add(Hint(S("field.fbd_title_offset_hint")));
        var titlePlate = new CheckBox { Content = S("field.fbd_title_plate"), IsChecked = n.FbdTitlePlate, Foreground = B(_theme.Text), Margin = new Thickness(0, 2, 0, 2) };
        int plateGeneration = _inspectorGeneration;
        bool plateArmed = false;
        titlePlate.GotFocus += (_, _) => plateArmed = true;
        titlePlate.PointerPressed += (_, _) => plateArmed = true;
        titlePlate.IsCheckedChanged += (_, _) =>
        {
            if (_suppress || !plateArmed || plateGeneration != _inspectorGeneration) return;
            _vm.BeginGesture(); n.FbdTitlePlate = titlePlate.IsChecked == true; _vm.EndGesture(); _vm.Touch();
        };
        panel.Children.Add(titlePlate);
        AddStringField(panel, "field.fbd_left_labels", n.FbdLeftLabels ?? "", v => n.FbdLeftLabels = v, true);
        AddStringField(panel, "field.fbd_right_labels", n.FbdRightLabels ?? "", v => n.FbdRightLabels = v, true);
        AddNumberStepper(panel, "field.block_width", n.W, FbdSettings.MinWidth, FbdSettings.MaxWidth, 10, " мм", v => _vm.ResizeNode(n, n.X, n.Y, v, n.H));
        AddNumberStepper(panel, "field.block_height", n.H, FbdSettings.MinHeight, FbdSettings.MaxHeight, 10, " мм", v => { _vm.ResizeNode(n, n.X, n.Y, n.W, v); GeometryChanged(); });
    }

    /// <summary>Размер шрифта в свойствах: кнопки − и +, между ними текущее значение в px.</summary>
    private void AddFontSizeStepper(Panel panel, string labelKey, double value, double min, double max, Action<double> apply)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        AddField(panel, labelKey, row);
        double current = value;
        Button MakeButton(string glyph, string tipKey, Action onClick)
        {
            var b = new Button
            {
                Content = glyph, Width = 36, Height = 34, Padding = new Thickness(0), FontSize = 19, FontWeight = FontWeight.SemiBold,
                Background = B(_theme.PanelAlt), Foreground = B(_theme.Text), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(b, S(tipKey));
            AttachAutoRepeat(b, onClick);
            row.Children.Add(b);
            return b;
        }

        TextBlock? valueText = null;
        Button? minus = null, plus = null;
        void Refresh()
        {
            if (valueText is not null) valueText.Text = current.ToString("0.##", CultureInfo.InvariantCulture) + " px";
            if (minus is not null) minus.IsEnabled = current > min + 0.0001;
            if (plus is not null) plus.IsEnabled = current < max - 0.0001;
        }
        void Step(double delta)
        {
            double next = FontSizing.StepSize(current, delta, min, max);
            if (Math.Abs(next - current) < 0.0001) return;
            _vm.BeginGesture();
            current = next;
            apply(current);
            _vm.EndGesture();
            _vm.Touch();
            Refresh();
        }

        minus = MakeButton("−", "field.font_smaller", () => Step(-FontSizing.Step));
        valueText = new TextBlock
        {
            Text = current.ToString("0.##", CultureInfo.InvariantCulture) + " px", MinWidth = 64, TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Foreground = B(_theme.Text), FontSize = 14, FontWeight = FontWeight.SemiBold,
        };
        row.Children.Add(valueText);
        plus = MakeButton("+", "field.font_larger", () => Step(FontSizing.Step));
        Refresh();
    }

    private void BuildLinkInspector(StackPanel panel, MapLink link)
    {
        panel.Children.Add(SectionTitle(S("inspector.link")));
        var from = DiagramRenderer.Find(_vm.Document, link.From); var to = DiagramRenderer.Find(_vm.Document, link.To);
        panel.Children.Add(Hint((from?.Title ?? link.From) + "  →  " + (to?.Title ?? link.To)));
        var actions = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        AddInspectorButton(actions, "cmd.delete", () => _vm.DeleteCommand.Execute(null));
        panel.Children.Add(actions);
        AddStringField(panel, "field.label", link.Label, v => link.Label = v);
        AddFontSizeStepper(panel, "field.link_label_size", FontSizing.EffectiveLinkLabel(link), FontSizing.MinSize, FontSizing.LabelMax,
            v => link.LabelSize = Math.Clamp(v, FontSizing.MinSize, FontSizing.LabelMax));
        AddChoice(panel, "field.style", link.Style, "style.", MapKinds.LinkStyles, v => link.Style = v);
        AddChoice(panel, "field.color", link.Color, "accent.", MapKinds.LinkColors, v => link.Color = v);
        AddLinkThicknessChoice(panel);
        panel.Children.Add(Hint(S("field.link_thickness_hint")));
        AddChoice(panel, "field.from_side", link.FromSide, "side.", MapKinds.Sides, v => { link.FromSide = v; link.FromPin = null; });
        AddChoice(panel, "field.to_side", link.ToSide, "side.", MapKinds.Sides, v => { link.ToSide = v; link.ToPin = null; });
    }

    private void BuildMultiInspector(StackPanel panel)
    {
        panel.Children.Add(SectionTitle(F("inspector.multi", _vm.SelectedIds.Count)));
        panel.Children.Add(Hint(S("inspector.multi_hint")));
        panel.Children.Add(new TextBlock { Text = S("inspector.actions"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        AddInspectorButton(actions, "cmd.duplicate", () => _vm.DuplicateCommand.Execute(null));
        AddInspectorButton(actions, "cmd.delete", () => _vm.DeleteCommand.Execute(null));
        AddInspectorButton(actions, "cmd.group", () => _vm.GroupCommand.Execute(null));
        AddInspectorButton(actions, "cmd.front", () => _vm.FrontCommand.Execute(null));
        AddInspectorButton(actions, "cmd.back", () => _vm.BackCommand.Execute(null));
        panel.Children.Add(actions);
        panel.Children.Add(new TextBlock { Text = S("cmd.align_group"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 0) });
        var align = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, mode) in new[] { ("cmd.align_left", "left"), ("cmd.align_center", "center"), ("cmd.align_right", "right"), ("cmd.align_top", "top"), ("cmd.align_middle", "middle"), ("cmd.align_bottom", "bottom") })
            AddInspectorButton(align, key, () => _vm.Align(mode));
        panel.Children.Add(align);
        panel.Children.Add(new TextBlock { Text = S("cmd.distribute_group"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        var distribute = new WrapPanel { Orientation = Orientation.Horizontal };
        AddInspectorButton(distribute, "cmd.dist_h", () => _vm.Distribute("h"));
        AddInspectorButton(distribute, "cmd.dist_v", () => _vm.Distribute("v"));
        panel.Children.Add(distribute);
    }

    private void BuildDocumentInspector(StackPanel panel)
    {
        panel.Children.Add(SectionTitle(S("inspector.document")));
        panel.Children.Add(Hint(S("inspector.empty")));
        // Толщина — свойство всего документа: выбор действует на все стрелки и сохраняется в файле схемы.
        panel.Children.Add(new TextBlock { Text = S("inspector.links"), Foreground = B(_theme.Text), FontSize = 14, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        AddLinkThicknessChoice(panel);
        panel.Children.Add(Hint(S("field.link_thickness_hint")));
        // Формат листа — сразу наверху свойств документа, без прокрутки к числовым полям.
        panel.Children.Add(new TextBlock { Text = S("inspector.canvas"), Foreground = B(_theme.Muted), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(Hint(S("inspector.canvas_hint")));
        panel.Children.Add(new TextBlock { Text = S("inspector.canvas_presets"), Foreground = B(_theme.Text), FontSize = 12, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 6, 0, 3) });
        // Постоянно видимый список: встроенные форматы и сохранённые именованные размеры.
        var presetList = new ListBox
        {
            Background = B(_theme.InputBg), BorderBrush = B(_theme.Line), BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch, MaxHeight = 196, Padding = new Thickness(0),
        };
        ListBoxItem? matchingItem = null;
        CanvasFormat? selectedFormat = null;
        int presetGeneration = _inspectorGeneration;
        bool presetArmed = false;
        foreach (CanvasFormat format in AvailableCanvasFormats())
        {
            var chosen = format;
            var item = new ListBoxItem { Content = FormatLabel(chosen), Tag = chosen, Foreground = B(_theme.Text), Padding = new Thickness(8, 5), FontSize = 13 };
            presetList.Items.Add(item);
            if (Math.Abs(chosen.Width - _vm.Document.Width) < 0.01 && Math.Abs(chosen.Height - _vm.Document.Height) < 0.01)
            {
                matchingItem = item; selectedFormat = chosen;
            }
        }
        presetList.SelectedItem = matchingItem;
        panel.Children.Add(presetList);
        Button? deletePreset = null;
        presetList.GotFocus += (_, _) => presetArmed = true;
        presetList.PointerPressed += (_, _) => presetArmed = true;
        presetList.SelectionChanged += (_, _) =>
        {
            if (_suppress || !presetArmed || presetGeneration != _inspectorGeneration || presetList.SelectedItem is not ListBoxItem item || item.Tag is not CanvasFormat chosen) return;
            selectedFormat = chosen;
            if (deletePreset is not null) deletePreset.IsEnabled = chosen.IsUserPreset;
            ApplyCanvasFormat(chosen);
        };
        var presetName = MakeBox("");
        presetName.PlaceholderText = S("cmd.preset_name_hint");
        presetName.MaxLength = 48;
        AddField(panel, "cmd.preset_name", presetName);
        var presetButtons = new WrapPanel { Orientation = Orientation.Horizontal };
        AddInspectorButton(presetButtons, "cmd.preset_save", () => SaveCanvasPreset(presetName.Text));
        deletePreset = AddInspectorButton(presetButtons, "cmd.preset_delete", () => { if (selectedFormat is not null) DeleteCanvasPreset(selectedFormat); });
        deletePreset.IsEnabled = selectedFormat?.IsUserPreset == true;
        panel.Children.Add(presetButtons);
        AddNumberStepper(panel, "field.width", _vm.Document.Width, CanvasFormats.MinWidth, CanvasFormats.MaxSide, 50, " мм", v =>
        {
            double next = Math.Clamp(v, CanvasFormats.MinWidth, CanvasFormats.MaxSide);
            if (Math.Abs(next - _vm.Document.Width) < 0.001) return;
            Logging.Write("canvas width field: " + _vm.Document.Width.ToString("0.#", CultureInfo.InvariantCulture) + " -> " + next.ToString("0.#", CultureInfo.InvariantCulture));
            _vm.Document.Width = next; _vm.ClampNodesToCanvas();
        });
        AddNumberStepper(panel, "field.height", _vm.Document.Height, CanvasFormats.MinHeight, CanvasFormats.MaxSide, 50, " мм", v =>
        {
            double next = Math.Clamp(v, CanvasFormats.MinHeight, CanvasFormats.MaxSide);
            if (Math.Abs(next - _vm.Document.Height) < 0.001) return;
            Logging.Write("canvas height field: " + _vm.Document.Height.ToString("0.#", CultureInfo.InvariantCulture) + " -> " + next.ToString("0.#", CultureInfo.InvariantCulture));
            _vm.Document.Height = next; _vm.ClampNodesToCanvas();
        });
        panel.Children.Add(new TextBlock { Text = S("inspector.examples"), Foreground = B(_theme.Muted), FontSize = 11, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        var examples = new WrapPanel { Orientation = Orientation.Horizontal };
        AddInspectorButton(examples, "cmd.demo", () => _ = LoadDemoWithConfirmationAsync());
        AddInspectorButton(examples, "cmd.sample", () => _vm.LoadSampleCommand.Execute(null));
        AddInspectorButton(examples, "cmd.sample_weather", () => _vm.LoadWeatherCommand.Execute(null));
        panel.Children.Add(examples);
        AddNumberStepper(panel, "field.grid", _vm.Document.Grid, 4, 100, 1, " мм", v => { _vm.Document.Grid = (int)Math.Round(v); });
        var snap = new CheckBox { Content = S("field.snap"), IsChecked = _vm.Document.Snap, Foreground = B(_theme.Text), Margin = new Thickness(0, 8, 0, 0) };
        int snapGeneration = _inspectorGeneration;
        bool snapArmed = false;
        snap.GotFocus += (_, _) => snapArmed = true;
        snap.PointerPressed += (_, _) => snapArmed = true;
        snap.IsCheckedChanged += (_, _) =>
        {
            if (_suppress || !snapArmed || snapGeneration != _inspectorGeneration) return;
            _vm.BeginGesture(); _vm.Document.Snap = snap.IsChecked == true; _vm.EndGesture(); _vm.Touch();
        };
        panel.Children.Add(snap);
    }

    /// <summary>Общий выбор толщины всех стрелок текущей схемы; значение хранится в MapDocument.</summary>
    private void AddLinkThicknessChoice(Panel panel)
    {
        AddChoice(panel, "field.link_thickness", LinkThicknessSettings.KeyFor(_vm.Document.LinkThickness), "thickness.", LinkThicknessSettings.Keys, key =>
        {
            double next = LinkThicknessSettings.FromKey(key);
            if (Math.Abs(next - _vm.Document.LinkThickness) < 0.0001) return;
            _vm.Document.LinkThickness = next;
            Logging.Write("link thickness: " + key + " " + next.ToString("0.#", CultureInfo.InvariantCulture) + " px");
        });
    }

    // --- Диалоги и экспорт: файловые окна открываются сервисом оболочки, логика — в VM/сервисах. ---
    private static FilePickerFileType MapType() => new(MapStrings.Instance.Get("dialog.file_type")) { Patterns = new[] { "*.map.json", "*.json" } };

    private async void OnRequestOpen()
    {
        try
        {
            var top = TopLevel.GetTopLevel(this); if (top is null) return;
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            { Title = S("dialog.open_title"), AllowMultiple = false, FileTypeFilter = new[] { MapType() } });
            if (files.Count > 0) { _vm.OpenPath(files[0].Path.LocalPath); Fit(); }
        }
        catch (Exception ex) { Error(ex); }
    }

    /// <summary>Сохранение через выбор файла; true — схема действительно записана.</summary>
    private async Task<bool> SaveInteractiveAsync(bool forcePicker = false)
    {
        try
        {
            if (!forcePicker && !string.IsNullOrWhiteSpace(_vm.FilePath)) return _vm.SaveToPath(_vm.FilePath);
            var top = TopLevel.GetTopLevel(this); if (top is null) return false;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = S("dialog.save_title"), SuggestedFileName = S("dialog.default_name"),
                FileTypeChoices = new[] { MapType() }, DefaultExtension = "json", ShowOverwritePrompt = true,
            });
            return file is not null && _vm.SaveToPath(file.Path.LocalPath);
        }
        catch (Exception ex) { Error(ex); return false; }
    }

    private async void OnRequestSaveAs() => await SaveInteractiveAsync(true);

    /// <summary>Новый холст только после проверки несохранённых правок.</summary>
    private async Task NewWithConfirmationAsync()
    {
        try
        {
            if (!await ConfirmReplaceCurrentAsync()) return;
            _vm.New();
            _canvas.Focus();
            Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
            Logging.Write("new canvas");
        }
        catch (Exception ex) { Error(ex); }
    }

    /// <summary>Перед заменой холста предлагает сохранить реальные правки; отмена и отказ пикера остановят действие.</summary>
    private async Task<bool> ConfirmReplaceCurrentAsync(string? detail = null)
    {
        if (!_vm.Dirty) return true;
        if (TopLevel.GetTopLevel(this) is not Window owner) return false;
        var choice = await MapConfirmDialog.AskUnsavedAsync(owner, _runtime, _vm.Document.Title, detail);
        if (choice == MapConfirmDialog.Choice.Cancel) return false;
        if (choice == MapConfirmDialog.Choice.Save && !await SaveInteractiveAsync()) return false;
        return true;
    }

    /// <summary>Кнопка «Демо Пример»: большой редактируемый образец 3000×2000 мм и вписать в окно.</summary>
    private async Task LoadDemoWithConfirmationAsync()
    {
        try
        {
            if (!await ConfirmReplaceCurrentAsync(S("dialog.unsaved.demo_detail"))) return;
            _vm.LoadDemo();
            _canvas.Focus();
            Dispatcher.UIThread.Post(Fit, DispatcherPriority.Background);
            Logging.Write("demo example loaded");
        }
        catch (Exception ex) { Error(ex); }
    }

    /// <summary>Очистка после предупреждения; действие попадает в отмену Ctrl+Z.</summary>
    private async Task ConfirmClearCanvasAsync()
    {
        try
        {
            if (_vm.IsCanvasEmpty) { _vm.SetStatusKey("status.canvas_empty"); return; }
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            var choice = await MapConfirmDialog.ConfirmClearAsync(owner, _runtime, _vm.Document.Nodes.Count, _vm.Document.Links.Count);
            if (choice != MapConfirmDialog.Choice.Discard) return;
            if (_vm.ClearCanvas()) Logging.Write("canvas cleared");
            _canvas.Focus();
        }
        catch (Exception ex) { Error(ex); }
    }

    private async void OnRequestExport(string format)
    {
        try
        {
            format = (format ?? "png").ToLowerInvariant();
            if (!ExportService.Formats.Contains(format)) { _vm.SetStatusKey("status.unsupported"); return; }
            var top = TopLevel.GetTopLevel(this); if (top is null) return;
            string ext = format;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = F("dialog.export_title", format.ToUpperInvariant()),
                SuggestedFileName = S("dialog.export_name") + "." + ext,
                FileTypeChoices = new[] { new FilePickerFileType(format.ToUpperInvariant()) { Patterns = new[] { "*." + ext } } },
                DefaultExtension = ext, ShowOverwritePrompt = true,
            });
            if (file is null) return;
            string path = file.Path.LocalPath;
            var spec = SiaThemeRuntime.Resolve(_runtime.State.ThemeId);
            ExportService.Export(path, format, _vm.Document, spec, spec.DisplayName ?? spec.Id);
            _vm.SetStatusKey("status.exported", path);
            Logging.Write("exported " + format + ": " + path);
        }
        catch (Exception ex) { Error(ex); }
    }

    public void Dispose()
    {
        _vm.Changed -= OnDocumentChanged;
        _vm.SelectionChanged -= RebuildInspector;
        _vm.StructureChanged -= RebuildInspector;
        _vm.HistoryChanged -= UpdateHistory;
        _vm.StatusChanged -= UpdateStatus;
        _vm.RequestOpen -= OnRequestOpen;
        _vm.RequestSaveAs -= OnRequestSaveAs;
        _vm.RequestExport -= OnRequestExport;
        _vm.RequestFit -= Fit;
        _canvas.PanRequested -= PanCanvas;
        _scroll.RemoveHandler(InputElement.PointerWheelChangedEvent, OnCanvasWheel);
        if (_top is not null)
        {
            _top.RemoveHandler(InputElement.KeyDownEvent, OnTopKeyDown);
            _top = null;
        }
    }
}
