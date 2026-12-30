/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text.Json;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.ViewModels;

namespace SiaPLC.Map.Services;

/// <summary>Автономная проверка модели и экспортёра, запускается только ключом --smoke-test.</summary>
public static class SelfTest
{
    public static object Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var checks = new List<string>();
        void Ok(string name) => checks.Add(name);

        var vm = new MapViewModel();
        vm.LoadSiaDesk();
        if (vm.Document.Nodes.Count != 15 || vm.Document.Links.Count != 3) throw new Exception("sample counts");
        Ok("sample_sia_desk_15_3");
        var client = vm.Document.Nodes.First(n => n.Id == "client");
        double x0 = client.X, y0 = client.Y;
        vm.SelectNode("client", false, false);
        vm.BeginGesture(); vm.OffsetNode("client", 30, 20); vm.EndGesture();
        if (!vm.Dirty || !vm.CanUndo || client.X != x0 + 30) throw new Exception("move/undo state");
        vm.UndoCommand.Execute(null);
        client = vm.Document.Nodes.First(n => n.Id == "client");
        if (client.X != x0 || client.Y != y0) throw new Exception("undo position");
        Ok("drag_snapshot_undo");
        vm.RedoCommand.Execute(null);
        client = vm.Document.Nodes.First(n => n.Id == "client");
        if (client.X != x0 + 30) throw new Exception("redo position");
        Ok("redo");

        // Перемещение контейнера ведёт всех детей.
        var service = vm.Document.Nodes.First(n => n.Kind == "container");
        var child = vm.Document.Nodes.First(n => n.Id == service.Children[0]);
        double cx = child.X, cy = child.Y;
        vm.BeginGesture(); vm.OffsetNode(service.Id, 20, 10); vm.EndGesture();
        if (child.X != cx + 20 || child.Y != cy + 10) throw new Exception("container children move");
        vm.UndoCommand.Execute(null);
        Ok("container_moves_children");

        // Изменение размера.
        vm.SelectNode("client", false, false);
        client = vm.SingleNode!;
        vm.BeginGesture(); vm.ResizeNode(client, client.X, client.Y, 410, 180); vm.EndGesture();
        if (client.W != 410 || client.H != 180) throw new Exception("resize");
        Ok("resize");

        // Создание связи в режиме стрелки.
        var n1 = vm.AddNode("card", 100, 760);
        var n2 = vm.AddNode("role", 500, 760);
        int links = vm.Document.Links.Count;
        vm.SetLinkMode(true); vm.LinkClick(n1.Id); vm.LinkClick(n2.Id);
        if (vm.Document.Links.Count != links + 1 || vm.LinkMode || vm.SelectedLinkId is null) throw new Exception("link create");
        Ok("arrow_create");
        var link = vm.SingleLink!;
        link.Label = "поток"; link.Style = "dashed"; link.Color = "blue";
        vm.Touch(); vm.EndGesture();
        Ok("arrow_properties");

        // Мультивыделение, выравнивание, дублирование, группа и её разбор.
        vm.SelectMany(new[] { n1.Id, n2.Id });
        vm.Align("top");
        if (vm.Document.Nodes.First(n => n.Id == n1.Id).Y != vm.Document.Nodes.First(n => n.Id == n2.Id).Y) throw new Exception("align");
        Ok("align");
        int beforeDup = vm.Document.Nodes.Count;
        vm.DuplicateCommand.Execute(null);
        if (vm.Document.Nodes.Count != beforeDup + 2 || vm.SelectedIds.Count != 2) throw new Exception("duplicate");
        vm.UndoCommand.Execute(null);
        if (vm.Document.Nodes.Count != beforeDup) throw new Exception("duplicate undo");
        Ok("duplicate_undo");
        vm.SelectMany(new[] { n1.Id, n2.Id });
        vm.GroupCommand.Execute(null);
        var group = vm.SingleNode;
        if (group is null || group.Kind != "container" || group.Children.Count != 2) throw new Exception("group");
        vm.UngroupCommand.Execute(null);
        if (vm.Document.Nodes.Any(n => n.Id == group.Id)) throw new Exception("ungroup");
        Ok("group_ungroup");

        // Сохранение и обратное чтение.
        string path = Path.Combine(directory, "roundtrip.map.json");
        if (!vm.SaveToPath(path)) throw new Exception("save");
        var vm2 = new MapViewModel();
        if (!vm2.OpenPath(path) || vm2.Document.Nodes.Count != vm.Document.Nodes.Count || vm2.Document.Links.Count != vm.Document.Links.Count)
            throw new Exception("load");
        Ok("save_load_json");

        // Чистая математика жестов: колесо вокруг курсора и панорамирование средней кнопкой.
        double zoomedIn = ViewportMath.ZoomByWheel(1.0, 1);
        if (Math.Abs(zoomedIn - 1.15) > 1e-9 || ViewportMath.ZoomByWheel(2.49, 10) != ViewportMath.MaxZoom || ViewportMath.ZoomByWheel(0.21, -10) != ViewportMath.MinZoom)
            throw new Exception("wheel zoom");
        double anchor = ViewportMath.ZoomAnchorOffset(200, 1.15, 50);
        if (Math.Abs(anchor - 180) > 1e-9) throw new Exception("zoom anchor");
        Ok("wheel_zoom_around_pointer");
        if (ViewportMath.ClampOffset(-30, 1500, 800) != 0 || Math.Abs(ViewportMath.ClampOffset(999, 1500, 800) - 700) > 1e-9 || Math.Abs(ViewportMath.PanOffset(300, 40, 1500, 800) - 260) > 1e-9)
            throw new Exception("middle-button pan");
        Ok("middle_button_pan");

        var doc = SampleMaps.SiaDeskService();
        MapStorage.Save(doc, Path.Combine(directory, "SiaDeskService.map.json"));
        MapStorage.Save(SampleMaps.SiaPlcWeather(), Path.Combine(directory, "WeatherCommand.map.json"));
        Ok("sample_files_dumped");
        var formats = new List<object>();
        foreach (string themeId in new[] { "luma-1", "vectra-9", "kiber-7", "qubit-11" })
        {
            var theme = SiaThemeRuntime.Resolve(themeId);
            string pathPng = Path.Combine(directory, "SiaDeskService-" + themeId + ".png");
            ExportService.Export(pathPng, "png", doc, theme, theme.DisplayName ?? theme.Id);
            formats.Add(new { theme = themeId, file = Path.GetFileName(pathPng), bytes = new FileInfo(pathPng).Length });
            Ok("export_png_" + themeId);
        }
        var luma = SiaThemeRuntime.Resolve("luma-1");
        foreach (string fmt in new[] { "webp", "svg", "pdf" })
        {
            string path2 = Path.Combine(directory, "SiaDeskService-luma-1." + fmt);
            ExportService.Export(path2, fmt, doc, luma, luma.DisplayName ?? "LUMA-1");
            formats.Add(new { theme = "luma-1", file = Path.GetFileName(path2), bytes = new FileInfo(path2).Length });
            Ok("export_" + fmt);
        }
        var weather = SampleMaps.SiaPlcWeather();
        var weatherPath = Path.Combine(directory, "WeatherCommand-luma-1.png");
        ExportService.Export(weatherPath, "png", weather, luma, luma.DisplayName ?? "LUMA-1");
        Ok("export_weather_png");

        var result = new { ok = true, checks, createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), formats };
        File.WriteAllText(Path.Combine(directory, "self-test.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));
        return result;
    }
}
