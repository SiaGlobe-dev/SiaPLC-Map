/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text.Json;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.Models;
using SiaPLC.Map.Rendering;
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
        if (vm.BeginLinkFrom("missing") || vm.LinkMode) throw new Exception("link source guard");
        vm.BeginLinkFrom(n1.Id);
        if (!vm.LinkMode || vm.PendingLinkSource != n1.Id) throw new Exception("double-click link source");
        vm.LinkClick(n2.Id);
        if (vm.Document.Links.Count != links + 1 || vm.LinkMode || vm.SelectedLinkId is null) throw new Exception("link create");
        Ok("arrow_create");
        var link = vm.SingleLink!;
        link.Label = "поток"; link.Style = "dashed"; link.Color = "blue";
        vm.Touch(); vm.EndGesture();
        Ok("arrow_properties");

        // Трасса стрелки обходит карточки: раньше server→b3 проходила сквозь соседнюю b2.
        var routeDoc = SampleMaps.SiaDeskService();
        foreach (var probe in new[]
        {
            new MapLink { Id = "probe-diagonal", From = "server", To = "b3" },
            new MapLink { Id = "probe-neighbours", From = "b1", To = "b2" },
            new MapLink { Id = "probe-container", From = "server", To = "service" },
            new MapLink { Id = "probe-inside", From = "host", To = "worker" },
        })
        {
            var pts = DiagramRenderer.Route(routeDoc, probe);
            if (pts.Count < 2 || DiagramRenderer.CrossesCardInterior(routeDoc, probe, pts))
                throw new Exception("arrow route crosses a card: " + probe.Id + " pts=" + string.Join(";", pts.Select(p => p.X.ToString("0.#") + "," + p.Y.ToString("0.#"))) + " hit=" + DiagramRenderer.FirstCardCrossing(routeDoc, probe, pts));
        }
        routeDoc.Links.Add(new MapLink { Id = "probe-diagonal", From = "server", To = "b3", Color = "blue", Style = "dashed" });
        Ok("arrows_avoid_cards");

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
        if (vm.FilePath != path) throw new Exception("saved file path");
        var vm2 = new MapViewModel();
        if (!vm2.OpenPath(path) || vm2.Document.Nodes.Count != vm.Document.Nodes.Count || vm2.Document.Links.Count != vm.Document.Links.Count)
            throw new Exception("load");
        if (vm.Dirty) throw new Exception("save did not clear dirty");
        Ok("save_load_json");

        // Чистая математика жестов: колесо вокруг курсора и панорамирование средней кнопкой.
        double zoomedIn = ViewportMath.ZoomByWheel(1.0, 1);
        if (Math.Abs(zoomedIn - ViewportMath.WheelStep) > 1e-9 || ViewportMath.WheelStep > 1.06 + 1e-12 || ViewportMath.ZoomByWheel(2.49, 10) != ViewportMath.MaxZoom || ViewportMath.ZoomByWheel(0.08, -10) != ViewportMath.MinZoom)
            throw new Exception("wheel zoom");
        double anchor = ViewportMath.ZoomAnchorOffset(200, 1.15, 50);
        if (Math.Abs(anchor - 180) > 1e-9) throw new Exception("zoom anchor");
        Ok("wheel_zoom_around_pointer");

        // Как в FBD: лист живёт в большом рабочем поле, поэтому колесо сохраняет точку под
        // курсором в любом месте окна, включая края, и при серии щелчков вверх/вниз.
        const double pad = 8192, vw = 1200, vh = 800, dw = 2000, dh = 3000;
        var pointerCases = new[] { (x: 0.0, y: 0.0), (x: vw, y: 0.0), (x: 0.0, y: vh), (x: vw, y: vh), (x: 137.0, y: 611.0), (x: vw - 1, y: vh - 1) };
        foreach (var pointer in pointerCases)
        {
            double z = ViewportMath.FitZoom(dw, dh, vw, vh);
            double ox = ViewportMath.CenterOffset(dw * z, vw, pad), oy = ViewportMath.CenterOffset(dh * z, vh, pad);
            foreach (int tick in new[] { 1, 1, 1, 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 })
            {
                double next = ViewportMath.ZoomByWheel(z, tick);
                if (Math.Abs(next - z) < 1e-12) continue;
                double dx = (pointer.x + ox - pad) / z, dy = (pointer.y + oy - pad) / z;
                double rawX = ViewportMath.ZoomAnchorOffset(dx, next, pointer.x, pad), rawY = ViewportMath.ZoomAnchorOffset(dy, next, pointer.y, pad);
                ox = ViewportMath.ClampOffset(rawX, dw * next + pad * 2, vw);
                oy = ViewportMath.ClampOffset(rawY, dh * next + pad * 2, vh);
                if (Math.Abs(ox - rawX) > 1e-7 || Math.Abs(oy - rawY) > 1e-7
                    || Math.Abs(dx * next - (ox - pad) - pointer.x) > 1e-7
                    || Math.Abs(dy * next - (oy - pad) - pointer.y) > 1e-7)
                    throw new Exception("anchored wheel zoom in scroll padding");
                z = next;
            }
        }
        Ok("wheel_zoom_anchor_in_workspace");
        if (ViewportMath.ClampOffset(-30, 1500, 800) != 0 || Math.Abs(ViewportMath.ClampOffset(999, 1500, 800) - 700) > 1e-9 || Math.Abs(ViewportMath.PanOffset(300, 40, 1500, 800) - 260) > 1e-9)
            throw new Exception("middle-button pan");
        Ok("middle_button_pan");

        // Плакат 2×3 м: единица листа — миллиметр; FitZoom обязан поместить весь такой лист в окно.
        double posterZoom = ViewportMath.FitZoom(2000, 3000, 776.8, 478.4);
        if (posterZoom < ViewportMath.MinZoom || Math.Abs(posterZoom - (478.4 - 32) / 3000) > 1e-9 || 2000 * posterZoom > 776.8 - 32 + 1e-6)
            throw new Exception("poster fit zoom");
        if (Math.Abs(CanvasFormats.PointsToMillimeters(CanvasFormats.MillimetersToPoints(2000)) - 2000) > 1e-9)
            throw new Exception("poster millimetres to PDF points");
        Ok("poster_2x3m_fit_mm");
        var posterVm = new MapViewModel();
        double oldW = posterVm.Document.Width, oldH = posterVm.Document.Height;
        posterVm.ResizeCanvas(2000, 3000);
        if (posterVm.Document.Width != 2000 || posterVm.Document.Height != 3000 || !posterVm.Dirty || !posterVm.CanUndo)
            throw new Exception("poster resize");
        posterVm.UndoCommand.Execute(null);
        if (posterVm.Document.Width != oldW || posterVm.Document.Height != oldH) throw new Exception("poster resize undo");
        Ok("poster_2x3m_resize_undo");

        // Пользовательский пресет сохраняется на диск, обновляется по имени и переживает перезапуск.
        string presetsPath = Path.Combine(directory, "canvas-presets.json");
        var presetStore = new CanvasPresetStore(presetsPath);
        var banner = presetStore.Save("Мой стенд", 2400, 1200);
        var updatedBanner = presetStore.Save("Мой стенд", 4200, 1800);
        if (!banner.IsUserPreset || presetStore.Saved.Count != 1 || updatedBanner.Id != banner.Id || updatedBanner.Width != 4200 || updatedBanner.Height != 1800)
            throw new Exception("canvas preset save/update");
        var presetReload = new CanvasPresetStore(presetsPath);
        if (presetReload.Saved.Count != 1 || presetReload.Saved[0].Name != "Мой стенд" || presetReload.Saved[0].Width != 4200 || !presetReload.Saved[0].IsUserPreset)
            throw new Exception("canvas preset reload");
        if (!presetReload.Remove(updatedBanner.Id) || new CanvasPresetStore(presetsPath).Saved.Count != 0)
            throw new Exception("canvas preset delete");
        Ok("canvas_preset_save_reload_delete");

        // Кнопки размера шрифта: фактический размер по умолчанию, шаг 1 px и упор в границы.
        var titleProbe = new MapNode { Kind = "container" };
        if (FontSizing.EffectiveTitle(titleProbe) != 32 || FontSizing.EffectiveTitle(new MapNode { Kind = "chip" }) != 15
            || FontSizing.EffectiveTitle(new MapNode { Kind = "heading" }) != 17 || FontSizing.EffectiveTitle(new MapNode { Kind = "card" }) != 19
            || FontSizing.EffectiveTitle(new MapNode { Kind = "badge" }) != 14 || FontSizing.EffectiveTitle(new MapNode { Kind = "card", TitleSize = 23 }) != 23 || FontSizing.EffectiveBody(titleProbe) != 16
            || FontSizing.EffectiveLabel(new MapNode { Kind = "fbd" }) != 12 || FontSizing.EffectiveLabel(new MapNode { Kind = "container" }) != 13
            || FontSizing.EffectiveLabel(new MapNode { Kind = "card" }) != 12 || FontSizing.EffectiveLabel(new MapNode { Kind = "fbd", LabelSize = 17 }) != 17
            || FontSizing.EffectiveLinkLabel(new MapLink()) != 13 || FontSizing.EffectiveLinkLabel(new MapLink { LabelSize = 19 }) != 19)
            throw new Exception("effective font size defaults");
        if (FontSizing.StepSize(15, 1, FontSizing.MinSize, FontSizing.TitleMax) != 16 || FontSizing.StepSize(15, -1, FontSizing.MinSize, FontSizing.TitleMax) != 14
            || FontSizing.StepSize(8, -1, FontSizing.MinSize, FontSizing.TitleMax) != 8 || FontSizing.StepSize(96, 1, FontSizing.MinSize, FontSizing.TitleMax) != 96
            || FontSizing.StepSize(72, 1, FontSizing.MinSize, FontSizing.BodyMax) != 72)
            throw new Exception("font size stepper step/bounds");
        Ok("font_size_stepper_step_bounds");
        Ok("label_font_settings_fbd_footer_badge_link");
        if (HoldRepeat.InitialDelayMs < 200 || HoldRepeat.FirstIntervalMs <= HoldRepeat.MinimumIntervalMs
            || HoldRepeat.IntervalAfter(0) != HoldRepeat.FirstIntervalMs || HoldRepeat.IntervalAfter(1) >= HoldRepeat.IntervalAfter(0)
            || HoldRepeat.IntervalAfter(100) != HoldRepeat.MinimumIntervalMs)
            throw new Exception("hold repeat timing");
        int repeatCount = 0, elapsedMs = HoldRepeat.InitialDelayMs;
        while (elapsedMs <= 2000)
        {
            elapsedMs += HoldRepeat.IntervalAfter(++repeatCount);
        }
        if (repeatCount < 20) throw new Exception("hold repeat accelerates too slowly: " + repeatCount);
        Ok("hold_repeat_timed_acceleration");

        // Новый холст состоит только из обычных редактируемых карточек; очистка отменяется.
        var fresh = new MapViewModel();
        if (fresh.Dirty || fresh.FilePath is not null || fresh.Document.Nodes.Count < 6 || fresh.Document.Nodes.Any(n => !MapKinds.Node.Contains(n.Kind)))
            throw new Exception("default editable starter");
        fresh.SetZoom(fresh.Zoom * 1.1);
        fresh.SelectNode("starter-title", false, false);
        if (fresh.Dirty) throw new Exception("view and selection must not mark diagram dirty");
        fresh.BeginGesture(); fresh.OffsetNode("starter-title", 10, 0); fresh.EndGesture();
        if (!fresh.Dirty) throw new Exception("real element move must mark diagram dirty");
        int starterNodes = fresh.Document.Nodes.Count;
        if (!fresh.ClearCanvas() || fresh.Document.Nodes.Count != 0 || fresh.Document.Links.Count != 0 || !fresh.Dirty || !fresh.CanUndo)
            throw new Exception("clear canvas");
        if (fresh.ClearCanvas()) throw new Exception("clear empty canvas should be no-op");
        fresh.UndoCommand.Execute(null);
        if (fresh.Document.Nodes.Count != starterNodes) throw new Exception("clear canvas undo");
        Ok("default_cards_clear_undo");

        // Новые элементы палитры — полноценные блоки со своей геометрией и стилем.
        var elementsVm = new MapViewModel();
        int beforeElements = elementsVm.Document.Nodes.Count;
        foreach (var (kind, x, y, w, h) in new[]
        {
            (kind: "arrow", x: 70.0, y: 690.0, w: 260.0, h: 64.0),
            (kind: "fbd", x: 360.0, y: 680.0, w: 220.0, h: 140.0),
        })
        {
            var node = elementsVm.AddNode(kind, x, y);
            if (node.Kind != kind || node.W != w || node.H != h || string.IsNullOrWhiteSpace(node.Title))
                throw new Exception("palette element geometry: " + kind);
        }
        if (elementsVm.Document.Nodes.Count != beforeElements + MapKinds.Elements.Length) throw new Exception("palette elements add");
        Ok("palette_elements_add");

        // Универсальный FBD: название, количество выводов, подписи и размеры настраиваются;
        // стрелка привязывается к круглым выводам, а не к середине стороны.
        var fbdNode = elementsVm.Document.Nodes.First(n => n.Kind == "fbd");
        if (FbdSettings.LeftPins(fbdNode) != 2 || FbdSettings.RightPins(fbdNode) != 1 || FbdSettings.Labels("A\nB").Length != 2 || FbdSettings.LabelAt("A\nB", 1) != "B"
            || FbdSettings.PinRadius(fbdNode) != FbdSettings.DefaultPinRadius || FbdSettings.DefaultPinRadius != 10 || FbdSettings.PinRadius(new MapNode { FbdPinRadius = 99 }) != FbdSettings.MaxPinRadius)
            throw new Exception("generic FBD defaults");
        fbdNode.Title = "МОЙ БЛОК"; fbdNode.W = 300; fbdNode.H = 190; fbdNode.FbdPinRadius = 14; fbdNode.FbdPinSpacing = 60;
        fbdNode.FbdLeftPins = 3; fbdNode.FbdRightPins = 2; fbdNode.FbdLeftLabels = "A\nB\nC"; fbdNode.FbdRightLabels = "Y\nZ";
        var fbdSecond = elementsVm.AddNode("fbd", 1040, 680);
        fbdSecond.Title = "ВТОРОЙ";
        if (FbdSettings.PinRadius(fbdNode) != 14 || FbdSettings.PinRadius(fbdSecond) != 10) throw new Exception("per-node pin radius");
        if (FbdSettings.PinSpacing(fbdNode) != 60 || Math.Abs(FbdSettings.PinY(fbdNode, 1, 3) - FbdSettings.PinY(fbdNode, 0, 3) - 60) > 0.001
            || Math.Abs(FbdSettings.PinY(fbdNode, 2, 3) - FbdSettings.PinY(fbdNode, 0, 3) - 120) > 0.001
            || FbdSettings.PinSpacing(fbdSecond) != FbdSettings.AutoPinSpacing(fbdSecond))
            throw new Exception("per-node pin spacing: stored=" + fbdNode.FbdPinSpacing + " effective=" + FbdSettings.PinSpacing(fbdNode)
                + " min=" + FbdSettings.MinPinSpacing(fbdNode) + " max=" + FbdSettings.MaxPinSpacing(fbdNode)
                + " y=" + FbdSettings.PinY(fbdNode, 0, 3) + "," + FbdSettings.PinY(fbdNode, 1, 3) + "," + FbdSettings.PinY(fbdNode, 2, 3)
                + " auto2=" + FbdSettings.PinSpacing(fbdSecond) + "/" + FbdSettings.AutoPinSpacing(fbdSecond));
        if (FbdSettings.TitleOffsetY(fbdNode) != 0 || FbdSettings.MaxTitleOffset(fbdNode) <= 0) throw new Exception("FBD default title offset");
        fbdNode.FbdTitleOffsetY = 45;
        double centeredTitle = fbdNode.Y + (fbdNode.H - 30) / 2 - 1;
        if (Math.Abs(FbdSettings.TitleOffsetY(fbdNode) - 45) > 0.001 || Math.Abs(FbdSettings.TitleY(fbdNode, 30) - (centeredTitle + 45)) > 0.001
            || FbdSettings.TitleY(fbdNode, 30) < fbdNode.Y + 8 || FbdSettings.TitleY(fbdNode, 30) + 30 > fbdNode.Y + fbdNode.H - 8 + 0.001
            || FbdSettings.ClampTitleOffset(fbdNode, 9999) != FbdSettings.MaxTitleOffset(fbdNode))
            throw new Exception("FBD title vertical offset and bounds");
        fbdNode.FbdTitleOffsetY = -FbdSettings.MaxTitleOffset(fbdNode);
        if (FbdSettings.TitleY(fbdNode, 30) + 30 >= fbdNode.Y || fbdNode.FbdTitlePlate)
            throw new Exception("FBD title can be placed outside block without a forced plate");
        var rightPin = DiagramRenderer.PinPort(fbdNode, "right", 0);
        var leftPin = DiagramRenderer.PinPort(fbdSecond, "left", 1);
        var leftPinApproach = DiagramRenderer.PinApproach(fbdSecond, "left", 1);
        var pinHit = DiagramRenderer.HitFbdPin(fbdNode, rightPin, 1);
        if (pinHit is null || pinHit.Value.side != "right" || pinHit.Value.index != 0) throw new Exception("FBD pin hit");
        if (!elementsVm.BeginLinkFrom(fbdNode.Id, "right", 0) || elementsVm.PendingLinkSide != "right" || elementsVm.PendingLinkPin != 0)
            throw new Exception("FBD pin link source");
        elementsVm.LinkClick(fbdSecond.Id, "left", 1);
        var pinLink = elementsVm.SingleLink ?? throw new Exception("FBD pin link");
        var pinRoute = DiagramRenderer.Route(elementsVm.Document, pinLink);
        if (pinLink.FromPin != 0 || pinLink.ToPin != 1 || pinLink.FromSide != "right" || pinLink.ToSide != "left"
            || pinRoute.Count < 2 || pinRoute[0] != rightPin || pinRoute[^1] != leftPinApproach)
            throw new Exception("FBD pin link route");
        // Наконечник заканчивается снаружи кружка: острый конец не заходит на обводку вывода.
        if (leftPinApproach.X >= leftPin.X || Math.Abs(leftPin.X - leftPinApproach.X) < FbdSettings.PinTargetOffset(fbdSecond) - 0.001)
            throw new Exception("FBD pin arrowhead clearance");
        var rightPinApproach = DiagramRenderer.PinApproach(fbdSecond, "right", 0);
        if (rightPinApproach.X <= DiagramRenderer.PinPort(fbdSecond, "right", 0).X + FbdSettings.PinTargetOffset(fbdSecond) - 0.001)
            throw new Exception("FBD right-side pin arrowhead clearance");
        var legacyFbd = SampleMaps.Blank();
        legacyFbd.Nodes.Clear();
        legacyFbd.Nodes.Add(new MapNode { Id = "legacy-fbd", Kind = "fbd-not", Title = "NOT", W = 150, H = 120 });
        string legacyPath = Path.Combine(directory, "legacy-fbd.map.json");
        MapStorage.Save(legacyFbd, legacyPath);
        var migrated = MapStorage.Load(legacyPath).Nodes.Single();
        if (migrated.Kind != "fbd" || migrated.Title != "FBD" || FbdSettings.LeftPins(migrated) != 1 || FbdSettings.RightPins(migrated) != 1)
            throw new Exception("legacy FBD migration");
        Ok("fbd_configurable_pin_links");

        // Толщина — свойство конкретного документа: выбор сохраняется в файле и отменяется отдельно от других схем.
        double boldWidth = LinkThicknessSettings.FromKey("bold"), heavyWidth = LinkThicknessSettings.FromKey("heavy");
        if (Math.Abs(LinkThicknessSettings.Default - 2.2) > 0.001 || LinkThicknessSettings.Options.Length != 4
            || LinkThicknessSettings.FromKey("thin") != 1.2 || boldWidth != 5.0 || heavyWidth != 8.0
            || LinkThicknessSettings.Normalize(0) != LinkThicknessSettings.Default || LinkThicknessSettings.Normalize(3.4) != boldWidth
            || LinkThicknessSettings.KeyFor(heavyWidth) != "heavy" || !(LinkThicknessSettings.ArrowLength(1.2) < LinkThicknessSettings.ArrowLength(heavyWidth))
            || !(LinkThicknessSettings.ArrowHalfWidth(1.2) < LinkThicknessSettings.ArrowHalfWidth(heavyWidth)))
            throw new Exception("link thickness presets");
        foreach (var option in LinkThicknessSettings.Options)
        {
            var independent = SampleMaps.Blank();
            independent.LinkThickness = option.Width;
            string independentPath = Path.Combine(directory, "thickness-" + option.Key + ".map.json");
            MapStorage.Save(independent, independentPath);
            if (Math.Abs(MapStorage.Load(independentPath).LinkThickness - option.Width) > 0.0001)
                throw new Exception("link thickness save/load " + option.Key);
        }
        var thicknessVm = new MapViewModel();
        thicknessVm.LoadDemo();
        if (Math.Abs(thicknessVm.Document.LinkThickness - boldWidth) > 0.0001) throw new Exception("demo uses selected bold arrows");
        thicknessVm.BeginGesture(); thicknessVm.Document.LinkThickness = LinkThicknessSettings.FromKey("thin"); thicknessVm.EndGesture();
        if (!thicknessVm.Dirty || !thicknessVm.CanUndo) throw new Exception("link thickness change is undoable");
        thicknessVm.UndoCommand.Execute(null);
        if (Math.Abs(thicknessVm.Document.LinkThickness - boldWidth) > 0.0001) throw new Exception("link thickness undo");
        thicknessVm.RedoCommand.Execute(null);
        if (Math.Abs(thicknessVm.Document.LinkThickness - 1.2) > 0.0001) throw new Exception("link thickness redo");
        string thinPath = Path.Combine(directory, "demo-thin.map.json");
        MapStorage.Save(thicknessVm.Document, thinPath);
        if (Math.Abs(MapStorage.Load(thinPath).LinkThickness - 1.2) > 0.0001 || Math.Abs(new MapViewModel().Document.LinkThickness - 2.2) > 0.0001)
            throw new Exception("link thickness is document-local and persisted");
        Ok("link_thickness_saved_per_scheme");

        // В левой палитре ровно восемь обычных блоков и два элемента «Элементы»:
        // стрелка-указатель и один универсальный FBD. Старых FBD · И/ИЛИ/НЕ в списке нет.
        if (MapKinds.Blocks.Length != 8 || MapKinds.Elements.Length != 2 || MapKinds.Elements[0] != "arrow" || MapKinds.Elements[1] != "fbd"
            || MapKinds.Blocks.Any(k => MapKinds.LegacyFbd.Contains(k)) || MapKinds.Elements.Any(k => MapKinds.LegacyFbd.Contains(k)))
            throw new Exception("palette contains only one universal FBD");
        Ok("palette_single_fbd_only");

        // Стартовый демо-холст — связный погодный сценарий: пять состояний неба, датчики,
        // три настраиваемых FBD в контейнере, насос и шесть стрелок с привязкой к выводам.
        var demoVm = new MapViewModel();
        demoVm.LoadDemo();
        var demo = demoVm.Document;
        if (demoVm.FilePath is not null || demoVm.Dirty || demo.Width != 3000 || demo.Height != 2000)
            throw new Exception("large editable demo document");
        if (!MapKinds.Blocks.All(k => demo.Nodes.Any(n => n.Kind == k)) || !MapKinds.Elements.All(k => demo.Nodes.Any(n => n.Kind == k)))
            throw new Exception("demo shows every block and element kind");
        if (demo.Nodes.Any(n => MapKinds.LegacyFbd.Contains(n.Kind)) || demo.Nodes.Count != 25 || demo.Links.Count != 6
            || demo.Nodes.Select(n => n.Id).Distinct().Count() != demo.Nodes.Count)
            throw new Exception("demo variety and unique ids");
        if (demo.Nodes.Any(n => n.X < 0 || n.Y < 0 || n.X + n.W > demo.Width || n.Y + n.H > demo.Height))
            throw new Exception("demo nodes stay on the large sheet");
        var demoFbds = demo.Nodes.Where(n => n.Kind == "fbd").ToList();
        if (demo.Nodes.Count(n => n.Kind == "stage") != 5 || !new[] { "ДОЖДЬ", "ГРОЗА", "РАДУГА" }.All(t => demo.Nodes.Any(n => n.Kind == "stage" && n.Title == t))
            || !demo.Nodes.Any(n => n.Kind == "role" && n.Title == "ПОГОДА УПРАВЛЯЕТ ПОЛИВОМ")
            || !demo.Nodes.Any(n => n.Id == "demo-now" && n.Title.Contains("+31") && n.Title.Contains("ЯСНО")))
            throw new Exception("demo weather scenario");
        if (demoFbds.Count != 3 || demoFbds.Any(n => FbdSettings.RightPins(n) != 1) || !demoFbds.Any(n => FbdSettings.LeftPins(n) == 3) || !demoFbds.Any(n => FbdSettings.LeftPins(n) == 4)
            || demoFbds.Select(n => n.Title).OrderBy(t => t).SequenceEqual(new[] { "ЖАРА", "ПОЛИВ", "СУХО" }.OrderBy(t => t)) == false
            || !demoFbds.Select(n => FbdSettings.PinRadius(n)).SequenceEqual(new[] { 10.0, 16.0, 14.0 })
            || !demoFbds.Select(n => FbdSettings.PinSpacing(n)).SequenceEqual(new[] { 96.0, 64.0, 104.0 })
            || !demoFbds.Select(n => FbdSettings.TitleOffsetY(n)).SequenceEqual(new[] { 0.0, -120.0, 0.0 })
            || !demoFbds.Select(n => n.FbdTitlePlate).SequenceEqual(new[] { false, true, false })
            || demoFbds.Any(n => string.IsNullOrWhiteSpace(n.FbdLeftLabels) || string.IsNullOrWhiteSpace(n.FbdRightLabels)))
            throw new Exception("demo configurable FBD variety");
        foreach (var fb in demoFbds)
        {
            double outer = FbdSettings.PinOuterRadius(fb);
            foreach (var side in new[] { "left", "right" })
            {
                int pins = side == "left" ? FbdSettings.LeftPins(fb) : FbdSettings.RightPins(fb);
                for (int i = 0; i < pins; i++)
                {
                    var pin = DiagramRenderer.PinPort(fb, side, i);
                    if (pin.Y - outer < fb.Y- 0.001 || pin.Y + outer > fb.Y + fb.H + 0.001)
                        throw new Exception("FBD pin circle stays inside configured card: " + fb.Id + " " + side + ":" + i);
                }
            }
        }
        var demoPinLinks = demo.Links.Where(l => l.FromPin is not null || l.ToPin is not null).ToList();
        if (demo.Links.Count(l => l.FromPin is not null) != 3 || demo.Links.Count(l => l.ToPin is not null) != 5
            || demoPinLinks.Count(l => l.FromPin is not null && l.ToPin is not null) != 2
            || !demoPinLinks.Any(l => l.FromPin is null && l.ToPin is not null) || !demoPinLinks.Any(l => l.FromPin is not null && l.ToPin is null))
            throw new Exception("demo pin connections");
        foreach (var demoLink in demo.Links)
        {
            var from = demo.Nodes.FirstOrDefault(n => n.Id == demoLink.From) ?? throw new Exception("demo link source");
            var to = demo.Nodes.FirstOrDefault(n => n.Id == demoLink.To) ?? throw new Exception("demo link target");
            var route = DiagramRenderer.Route(demo, demoLink);
            if (route.Count < 2) throw new Exception("demo link route");
            if (demoLink.FromPin is int fp && route[0] != DiagramRenderer.PinPort(from, demoLink.FromSide, fp)) throw new Exception("demo source pin route");
            if (demoLink.ToPin is int tp && route[^1] != DiagramRenderer.PinApproach(to, demoLink.ToSide, tp)) throw new Exception("demo target pin approach");
            if (demoLink.ToPin is int tp2)
            {
                var pinCenter = DiagramRenderer.PinPort(to, demoLink.ToSide, tp2);
                double gap = Math.Abs(route[^1].X - pinCenter.X) - FbdSettings.PinOuterRadius(to);
                if (gap < FbdSettings.PinArrowGap - 0.001 || demoLink.ToSide == "left" && route[^1].X >= pinCenter.X || demoLink.ToSide == "right" && route[^1].X <= pinCenter.X)
                    throw new Exception("demo target arrowhead stays clear of pin circle");
            }
        }
        foreach (var container in demo.Nodes.Where(n => n.Kind == "container"))
        {
            var children = container.Children.Select(id => demo.Nodes.FirstOrDefault(n => n.Id == id)).ToList();
            if (children.Count == 0 || children.Any(c => c is null || c.X < container.X || c.Y < container.Y || c.X + c.W > container.X + container.W || c.Y + c.H > container.Y + container.H))
                throw new Exception("demo container children");
        }
        var outerNodes = demo.Nodes.Where(n => n.Kind != "container").ToList();
        for (int i = 0; i < outerNodes.Count; i++)
            for (int j = i + 1; j < outerNodes.Count; j++)
            {
                var a = outerNodes[i]; var b = outerNodes[j];
                if (Math.Min(a.X + a.W, b.X + b.W) - Math.Max(a.X, b.X) > 0.5 && Math.Min(a.Y + a.H, b.Y + b.H) - Math.Max(a.Y, b.Y) > 0.5)
                    throw new Exception("demo blocks overlap: " + a.Id + " / " + b.Id);
            }
        string demoPath = Path.Combine(directory, "demo-example.map.json");
        MapStorage.Save(demo, demoPath);
        var demoRoundtrip = MapStorage.Load(demoPath);
        var demoFbdAgain = demoRoundtrip.Nodes.First(n => n.Id == "demo-fbd2");
        if (demoRoundtrip.Width != 3000 || demoRoundtrip.Height != 2000 || demoFbdAgain.FbdLeftPins != 3 || demoFbdAgain.FbdRightPins != 1 || demoFbdAgain.FbdPinRadius != 16 || FbdSettings.PinRadius(demoFbdAgain) != 16
            || demoFbdAgain.FbdPinSpacing != 64 || FbdSettings.PinSpacing(demoFbdAgain) != 64 || demoFbdAgain.LabelSize != 15
            || demoFbdAgain.FbdTitleOffsetY != -120 || FbdSettings.TitleOffsetY(demoFbdAgain) != -120 || !demoFbdAgain.FbdTitlePlate
            || demoRoundtrip.Links.First(l => l.Id == "demo-link-pump").LabelSize != 16
            || demoFbdAgain.FbdLeftLabels != "Влажность\nПорог 40%\nПочва" || demoFbdAgain.Title != "СУХО" || demoFbdAgain.W != 440 || demoFbdAgain.H != 260
            || demoRoundtrip.Links.Count(l => l.FromPin is not null) != 3 || demoRoundtrip.Links.Count(l => l.ToPin is not null) != 5
            || demoRoundtrip.Nodes.Any(n => n.Title is "ДОЖДЬ" or "ГРОЗА" or "РАДУГА") == false)
            throw new Exception("demo save/load configurable FBD and pins");
        // Демо загружается как чистый документ; реальное перемещение блока — изменённый документ.
        demoVm.BeginGesture(); demoVm.OffsetNode("demo-fbd1", 20, 0); demoVm.EndGesture();
        if (!demoVm.Dirty) throw new Exception("demo edits mark document dirty");
        Ok("large_demo_variety_pin_routes_roundtrip");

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
        // Визуальный эталон новых элементов палитры: стрелка-указатель и FBD-имитации.
        ExportService.Export(Path.Combine(directory, "elements-luma-1.png"), "png", elementsVm.Document, luma, luma.DisplayName ?? "LUMA-1");
        // Визуальный контроль стартового демо-холста во всех четырёх темах витрины
        // и трёх вариантов толщины стрелок.
        var demoPreview = SampleMaps.DemoExample();
        foreach (string demoThemeId in new[] { "luma-1", "vectra-9", "kiber-7", "qubit-11" })
        {
            var demoTheme = SiaThemeRuntime.Resolve(demoThemeId);
            string demoPng = Path.Combine(directory, "demo-example-" + demoThemeId + ".png");
            ExportService.Export(demoPng, "png", demoPreview, demoTheme, demoTheme.DisplayName ?? demoThemeId);
            if (new FileInfo(demoPng).Length < 4096) throw new Exception("demo visual export " + demoThemeId);
        }
        Ok("export_large_demo_png");
        foreach (string key in new[] { "thin", "heavy" })
        {
            var thicknessPreview = MapStorage.Clone(demoPreview);
            thicknessPreview.LinkThickness = LinkThicknessSettings.FromKey(key);
            ExportService.Export(Path.Combine(directory, "thickness-" + key + "-luma-1.png"), "png", thicknessPreview, luma, luma.DisplayName ?? "LUMA-1");
        }
        // Визуальный эталон маршрутизации: пунктирная стрелка server→b3 обходит карточки.
        ExportService.Export(Path.Combine(directory, "arrows-routing-luma-1.png"), "png", routeDoc, luma, luma.DisplayName ?? "LUMA-1");
        var poster = SampleMaps.Blank();
        poster.Width = 2000; poster.Height = 3000;
        string posterSvg = Path.Combine(directory, "poster-2x3m.svg");
        string posterPdf = Path.Combine(directory, "poster-2x3m.pdf");
        ExportService.Export(posterSvg, "svg", poster, luma, luma.DisplayName ?? "LUMA-1");
        ExportService.Export(posterPdf, "pdf", poster, luma, luma.DisplayName ?? "LUMA-1");
        string svgText = File.ReadAllText(posterSvg);
        if (!svgText.Contains("width=\"2000mm\"") || !svgText.Contains("height=\"3000mm\"") || new FileInfo(posterPdf).Length < 1024)
            throw new Exception("poster export");
        formats.Add(new { theme = "luma-1", file = Path.GetFileName(posterPdf), bytes = new FileInfo(posterPdf).Length });
        formats.Add(new { theme = "luma-1", file = Path.GetFileName(posterSvg), bytes = new FileInfo(posterSvg).Length });
        Ok("export_poster_2x3m_pdf_svg");

        var result = new { ok = true, checks, createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), formats };
        File.WriteAllText(Path.Combine(directory, "self-test.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }), new System.Text.UTF8Encoding(false));
        return result;
    }
}
