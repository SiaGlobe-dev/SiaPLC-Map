/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Controls;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;
using SiaPLC.Map.Services;
using SiaPLC.Map.ViewModels;
using SiaPLC.Map.Views;

namespace SiaPLC.Map.Views;

/// <summary>Главное окно штатной оболочки Kit. Владеет только прикладной моделью и EditorView.</summary>
public sealed class MainWindow : SiaShellWindow
{
    private readonly SiaUiRuntime _runtime;
    private readonly MapViewModel _vm = new();
    private readonly TextBlock _dirtyMark;
    private EditorView? _view;
    private bool _closed;

    public MainWindow(SiaUiRuntime runtime) : base(runtime)
    {
        _runtime = runtime;
        Width = 1600; Height = 1000; MinWidth = 1020; MinHeight = 680;
        MapStrings.Instance.SetLanguage(runtime.State.Language);
        _dirtyMark = new TextBlock
        {
            Text = "*", FontSize = 34, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(SiaThemeRuntime.Resolve(runtime.State.ThemeId).Accent)),
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -5, 2, 0), IsVisible = false,
        };
        ToolTip.SetTip(_dirtyMark, MapStrings.Instance.Get("status.dirty_star_tip"));
        InsertHeaderBeforeLanguage(_dirtyMark);
        _view = new EditorView(runtime, _vm);
        Body = _view;
        SetHeaderRight(new SiaPrivacyToggle(runtime));
        _vm.Changed += UpdateDirtyMark;
        _vm.HistoryChanged += UpdateDirtyMark;
        _vm.StatusChanged += UpdateDirtyMark;
        runtime.Changed += OnKitChanged;
        Closed += (_, _) =>
        {
            _closed = true; runtime.Changed -= OnKitChanged; _view?.Dispose(); _view = null;
            _vm.Changed -= UpdateDirtyMark; _vm.HistoryChanged -= UpdateDirtyMark; _vm.StatusChanged -= UpdateDirtyMark;
            if (MapProgramHost.CommandHandler == OnCommand) MapProgramHost.CommandHandler = null;
            Logging.Write("window closed");
        };
        MapProgramHost.CommandHandler = OnCommand;
        LoadStartDocument();
        UpdateDirtyMark();
        Logging.Write("started SiaPLC-Map " + runtime.Host.Version + " · editor ready");
    }

    /// <summary>Звёздочка-индикатор в шапке: слева от выбора языка, только при реальных правках схемы.</summary>
    private void UpdateDirtyMark()
    {
        if (_dirtyMark is null) return;
        _dirtyMark.IsVisible = _vm.Dirty;
        _dirtyMark.Foreground = new SolidColorBrush(Color.Parse(SiaThemeRuntime.Resolve(_runtime.State.ThemeId).Accent));
        ToolTip.SetTip(_dirtyMark, MapStrings.Instance.Get("status.dirty_star_tip"));
    }

    private void LoadStartDocument()
    {
        try
        {
            // При запуске показываем большой демонстрационный холст; сохранённые файлы не изменяем.
            _vm.LoadDemo();
            Logging.Write("startup demo example: " + _vm.Document.Nodes.Count + " blocks, " + _vm.Document.Links.Count + " links");
        }
        catch (Exception ex)
        {
            Logging.Write("start document: " + ex);
            _vm.LoadDocument(MapServicesFallback(), null);
        }
    }

    private static SiaPLC.Map.Models.MapDocument MapServicesFallback()
    {
        try { return SampleMaps.DemoExample(); }
        catch { return SampleMaps.Blank(); }
    }

    private void OnKitChanged()
    {
        if (_closed) return;
        MapStrings.Instance.SetLanguage(_runtime.State.Language);
        var old = _view;
        _view = new EditorView(_runtime, _vm);
        Body = _view;
        old?.Dispose();
        UpdateDirtyMark();
    }

    private string? OnCommand(string command)
    {
        switch (command)
        {
            case "map.save": _vm.SaveCommand.Execute(null); return _vm.Status;
            case "map.open": _vm.OpenCommand.Execute(null); return _vm.Status;
            case "map.export": _vm.ExportCommand.Execute("png"); return _vm.Status;
            case "updates.check":
                string message = OpenSetup();
                _vm.SetStatus(message);
                return message;
        }
        return null;
    }

    private static string OpenSetup()
    {
        try
        {
            string appDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            string installDir = Directory.GetParent(appDir)?.FullName ?? appDir;
            string setup = Path.Combine(installDir, "SiaSetup-SiaPLC.exe");
            if (!File.Exists(setup)) return MapStrings.Instance.Get("status.update_missing");
            Process.Start(new ProcessStartInfo(setup)
            {
                WorkingDirectory = installDir,
                UseShellExecute = true
            });
            return MapStrings.Instance.Get("status.update_started");
        }
        catch (Exception ex)
        {
            return MapStrings.Instance.Format("status.update_failed", ex.Message);
        }
    }
}
