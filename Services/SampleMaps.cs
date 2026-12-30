/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using SiaPLC.Map.Models;

namespace SiaPLC.Map.Services;

/// <summary>Готовые примеры и пустой документ. Только данные, без исполнения и генерации кода.</summary>
public static class SampleMaps
{
    private static int _seq;
    public static string Id(string prefix)
    {
        _seq++;
        return prefix + _seq.ToString("x");
    }

    public static MapDocument Blank()
    {
        var doc = new MapDocument
        {
            Title = "Новая тематическая схема",
            Subtitle = "Опишите архитектуру, роль или поток данных",
            Version = "0.1.0 · draft",
            TopBadge = "ТЕМАТИЧЕСКАЯ СХЕМА",
            FooterLeft = "SiaGlobe © 2026 · MIT · siaplc.ru",
            FooterNote = "Схема создана в SiaPLC-Map. Это не скриншот программы.",
            FooterRight = "SiaPLC-Map",
            Logo = "Sm",
        };
        doc.Nodes.Add(new MapNode
        {
            Id = "idea", Kind = "card", X = 560, Y = 360, W = 420, H = 210,
            Title = "Начните с карточки", Body = "Перетащите блок из палитры слева или нажмите на него.\nЗатем выберите блок и отредактируйте текст справа.",
            Footer = "SIA GLOBE · MAP", Accent = "orange", TitleSize = 26, BodySize = 18,
        });
        return doc;
    }

    public static MapDocument SiaPlcWeather()
    {
        var doc = new MapDocument
        {
            Title = "Погода по команде", Subtitle = "SiaPLC-FBD-Mini → SiaPLC-HMI-Mini · учебный пример", Version = "1.0 · схема",
            TopBadge = "ТЕМАТИЧЕСКАЯ СХЕМА · УЧЕБНЫЙ ПРИМЕР", FooterLeft = "SiaGlobe © 2026 · MIT · siaplc.ru",
            FooterNote = "Одна команда 1…14 — два облика иконки. Схема показывает поток данных, а не электрическую цепь.",
            FooterRight = "FBD → weather_code → HMI", Logo = "Wx", Width = 1560, Height = 880,
        };
        var items = new[]
        {
            ("start", "ПУСК", "RS-триггер\nвключает генератор", "orange"),
            ("pulse", "ИМПУЛЬСЫ", "500 мс / 500 мс\nфронты примерно 1 Гц", "blue"),
            ("count", "CTU", "Считает фронты\nPV = 14", "green"),
            ("limit", "LIMIT", "Ограничивает\nкоманду 0…14", "purple"),
            ("weather", "weather_code", "Число 1…14\nидёт в кубик HMI", "orange"),
        };
        var ids = new List<string>();
        for (int i = 0; i < items.Length; i++)
        {
            string id = items[i].Item1; ids.Add(id);
            doc.Nodes.Add(new MapNode
            {
                Id = id, Kind = "stage", X = 72 + i * 292, Y = 270, W = 250, H = 190,
                Title = items[i].Item2, Body = items[i].Item3, Accent = items[i].Item4, Footer = $"{i + 1:00} · ЭТАП",
                TitleSize = 20, BodySize = 17,
            });
        }
        for (int i = 0; i < ids.Count - 1; i++)
            doc.Links.Add(new MapLink { Id = "l" + i, From = ids[i], To = ids[i + 1], Color = "orange", Style = "solid" });
        doc.Nodes.Add(new MapNode
        {
            Id = "pogoda", Kind = "role", X = 72, Y = 548, W = 330, H = 190,
            Title = "SiaPogoda · контур", Body = "12 штатных контуров\n+ Малооблачно и Радуга", Footer = "iconSet: pogoda", Accent = "orange", TitleSize = 23, BodySize = 17,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "my", Kind = "role", X = 430, Y = 548, W = 330, H = 190,
            Title = "Мои эмодзи", Body = "10 авторских эмодзи\n+ 4 добавленных", Footer = "iconSet: my", Accent = "blue", TitleSize = 23, BodySize = 17,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "tip", Kind = "note", X = 820, Y = 590, W = 600, H = 105,
            Body = "Обе карточки читают один ключ weather_code. Число 0 или значение вне 1…14 показывают «Нет команды».\nТема пульта переключается штатным виджетом theme_switch и не меняет схему.", Accent = "muted",
        });
        doc.Links.Add(new MapLink { Id = "lw", From = "weather", To = "pogoda", Color = "orange", Style = "dashed", Label = "1…14", FromSide = "bottom", ToSide = "top" });
        doc.Links.Add(new MapLink { Id = "lmy", From = "weather", To = "my", Color = "orange", Style = "dashed", FromSide = "bottom", ToSide = "top" });
        return doc;
    }

    public static MapDocument SiaDeskService()
    {
        var doc = new MapDocument
        {
            Title = "SiaDeskService", Subtitle = "Системная служба удалённого доступа · Windows x64 · Rust",
            Version = "0.1.85 · release", TopBadge = "ТЕМАТИЧЕСКАЯ СХЕМА · НЕ СКРИНШОТ GUI",
            FooterLeft = "SiaGlobe © 2026 · MIT · siaplc.ru",
            FooterNote = "Иллюстрация роли и API. Внешний вид условный: у службы нет собственного окна.",
            FooterRight = "HTTP + WebSocket · порт 48803 · SiaDeskService 0.1.85 · release", Logo = "Ss",
            Width = 1560, Height = 960,
        };
        doc.Nodes.Add(new MapNode
        {
            Id = "service", Kind = "container", X = 465, Y = 155, W = 1015, H = 335,
            Title = "SiaDeskService", Badge = "Windows-служба · LocalSystem", Accent = "orange",
            TitleSize = 33, Children = { "host", "worker", "desk_note", "screen", "input", "stage1", "stage2" },
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "client", Kind = "role", X = 70, Y = 157, W = 325, H = 154, Title = "SiaDeskClient",
            Body = "Удалённое рабочее место: смотрит экран, управляет вводом.", Footer = "ЭКРАН · ВВОД · API 48803",
            Accent = "orange", TitleSize = 25, BodySize = 16,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "server", Kind = "role", X = 70, Y = 333, W = 325, H = 154, Title = "SiaDeskServer",
            Body = "Пульт на этом ПК: состояние, настройки, доступ и буфер.", Footer = "УПРАВЛЕНИЕ СЛУЖБОЙ",
            Accent = "orange", TitleSize = 25, BodySize = 16,
        });
        doc.Nodes.Add(new MapNode { Id = "host", Kind = "chip", X = 500, Y = 231, W = 180, H = 36, Title = "host · session 0", Accent = "orange" });
        doc.Nodes.Add(new MapNode { Id = "worker", Kind = "chip", X = 722, Y = 231, W = 198, H = 36, Title = "worker · session 1", Accent = "orange" });
        doc.Nodes.Add(new MapNode { Id = "desk_note", Kind = "note", X = 944, Y = 229, W = 440, H = 40, Body = "интерактивный рабочий стол пользователя", Accent = "muted", BodySize = 17 });
        doc.Nodes.Add(new MapNode { Id = "screen", Kind = "card", X = 500, Y = 283, W = 190, H = 158, Title = "ЭКРАН", Body = "DXGI-захват,\nтайловый поток,\nодиночные кадры\nJPEG/PNG.", Accent = "orange", TitleSize = 15, BodySize = 15 });
        doc.Nodes.Add(new MapNode { Id = "input", Kind = "card", X = 708, Y = 283, W = 188, H = 158, Title = "ВВОД", Body = "WebSocket мыши и\nклавиатуры →\nSendInput.", Accent = "orange", TitleSize = 15, BodySize = 15 });
        doc.Nodes.Add(new MapNode { Id = "stage1", Kind = "card", X = 914, Y = 283, W = 218, H = 158, Title = "ЭТАП 1 · ПАСПОРТ", Body = "Один слот active,\nrevision растёт.\nТолько JSON, без\nбайтов.", Accent = "orange", TitleSize = 15, BodySize = 15 });
        doc.Nodes.Add(new MapNode { Id = "stage2", Kind = "card", X = 1150, Y = 283, W = 285, H = 158, Title = "ЭТАП 2 · ПОТОК", Body = "Ретранслятор кусков\nдо 256 КБ, проверка\nSHA-256.", Accent = "orange", TitleSize = 15, BodySize = 15 });
        doc.Nodes.Add(new MapNode { Id = "section", Kind = "heading", X = 70, Y = 520, W = 1415, H = 28, Title = "ВОЗМОЖНОСТИ И ГРАНИЦЫ", Accent = "orange" });
        var bottom = new[]
        {
            ("b1", "Экран и ввод", "DXGI-захват рабочего стола,\nтайловый поток и кадры JPEG/PNG.\nWebSocket-ввод мыши и\nклавиатуры → SendInput.", "orange"),
            ("b2", "Этап 1 · паспорт", "POST /api/passport/publish: один\nслот active, revision растёт.\nGET /api/passport/current отдаёт\nпаспорт и состояние сторон.\nБайты файлов не передаются.", "orange"),
            ("b3", "Этап 2 · ретранслятор", "После вставки JSON создаёт\nсессию /api/stage2/request.\nПринимает куски до 262144 байт,\nсобирает .part, сверяет размер и\nSHA-256. Готовые данные забирает\nполучатель.", "orange"),
            ("b4", "Границы роли", "Служба не имеет собственного GUI.\nЕю управляет SiaDeskServer, а\nпользуется SiaDeskClient.\nНе удаляет JSON из цели и не\nраскладывает файлы в\nпользовательскую папку.", "muted"),
        };
        for (int i = 0; i < bottom.Length; i++)
            doc.Nodes.Add(new MapNode
            {
                Id = bottom[i].Item1, Kind = "card", X = 70 + i * 356, Y = 578, W = 336, H = 288,
                Title = bottom[i].Item2, Body = bottom[i].Item3, Accent = bottom[i].Item4,
                TitleSize = 24, BodySize = 17,
            });
        doc.Links.Add(new MapLink { Id = "lc", From = "client", To = "service", Color = "orange" });
        doc.Links.Add(new MapLink { Id = "ls", From = "server", To = "service", Color = "orange" });
        doc.Links.Add(new MapLink { Id = "lh", From = "host", To = "worker", Color = "orange" });
        return doc;
    }
}
