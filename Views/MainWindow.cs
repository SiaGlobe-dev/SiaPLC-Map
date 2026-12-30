/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia.Controls;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Controls;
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
    private EditorView? _view;
    private bool _closed;

    public MainWindow(SiaUiRuntime runtime) : base(runtime)
    {
        _runtime = runtime;
        Width = 1600; Height = 1000; MinWidth = 1020; MinHeight = 680;
        MapStrings.Instance.SetLanguage(runtime.State.Language);
        _view = new EditorView(runtime, _vm);
        Body = _view;
        SetHeaderRight(new SiaPrivacyToggle(runtime));
        runtime.Changed += OnKitChanged;
        Closed += (_, _) =>
        {
            _closed = true; runtime.Changed -= OnKitChanged; _view?.Dispose(); _view = null;
            if (MapProgramHost.CommandHandler == OnCommand) MapProgramHost.CommandHandler = null;
            Logging.Write("window closed");
        };
        MapProgramHost.CommandHandler = OnCommand;
        LoadStartDocument();
        Logging.Write("started SiaPLC-Map " + runtime.Host.Version + " · editor ready");
    }

    private void LoadStartDocument()
    {
        try
        {
            string path = MapStorage.DefaultMapPath;
            if (!File.Exists(path)) MapStorage.Save(SampleMaps.SiaDeskService(), path);
            if (!_vm.OpenPath(path)) _vm.LoadDocument(SampleMaps.SiaDeskService(), null);
            _vm.SetStatusKey("status.ready");
        }
        catch (Exception ex)
        {
            Logging.Write("start document: " + ex);
            _vm.LoadDocument(SampleMaps.SiaDeskService(), null);
        }
    }

    private void OnKitChanged()
    {
        if (_closed) return;
        MapStrings.Instance.SetLanguage(_runtime.State.Language);
        var old = _view;
        _view = new EditorView(_runtime, _vm);
        Body = _view;
        old?.Dispose();
    }

    private string? OnCommand(string command)
    {
        switch (command)
        {
            case "map.save": _vm.SaveCommand.Execute(null); return _vm.Status;
            case "map.open": _vm.OpenCommand.Execute(null); return _vm.Status;
            case "map.export": _vm.ExportCommand.Execute("png"); return _vm.Status;
            case "updates.check": return KitStrings.Instance.Get("status.update_local_only");
        }
        return null;
    }
}
