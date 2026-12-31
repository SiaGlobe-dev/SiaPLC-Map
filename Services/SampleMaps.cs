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
            Title = "Новая схема",
            Subtitle = "Стартовый набор редактируемых карточек",
        };
        // Новый холст — не жёстко нарисованная картинка, а обычные редактируемые карточки.
        // Всё лишнее можно выделить и удалить или очистить весь холст одной командой.
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-title", Kind = "role", X = 70, Y = 48, W = 900, H = 150,
            Title = "Новая схема", Body = "Опишите здесь назначение схемы, процесса или идеи.",
            Footer = "ТЕМАТИЧЕСКАЯ КАРТА", Accent = "orange", TitleSize = 36, BodySize = 19,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-badge", Kind = "badge", X = 1240, Y = 68, W = 250, H = 42,
            Title = "НОВЫЙ ХОЛСТ", Accent = "blue", TitleSize = 15,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-heading", Kind = "heading", X = 70, Y = 242, W = 1420, H = 34,
            Title = "КАК НАЧАТЬ", Accent = "orange", TitleSize = 20,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-step-1", Kind = "stage", X = 70, Y = 315, W = 440, H = 220,
            Title = "1 · Добавьте блоки", Body = "Перетащите нужную карточку из левой палитры на это место. Блок встанет туда, где вы отпустили мышь.",
            Footer = "ПАЛИТРА", Accent = "orange", TitleSize = 25, BodySize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-step-2", Kind = "stage", X = 530, Y = 315, W = 440, H = 220,
            Title = "2 · Наполните смыслом", Body = "Выберите блок на холсте и измените текст, цвет и размер шрифта в свойствах справа.",
            Footer = "ТЕКСТ И ЦВЕТ", Accent = "blue", TitleSize = 25, BodySize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-step-3", Kind = "stage", X = 990, Y = 315, W = 480, H = 220,
            Title = "3 · Свяжите стрелками", Body = "Дважды щёлкните по исходной карточке, затем нажмите на другую. Линия сама обойдёт карточки.",
            Footer = "СТРЕЛКИ", Accent = "green", TitleSize = 25, BodySize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "starter-note", Kind = "note", X = 70, Y = 575, W = 1420, H = 64,
            Body = "Всё на листе — обычные карточки: их можно двигать, менять и удалять. «Очистить холст» уберёт всё, а знак * слева от выбора языка в шапке покажет несохранённые изменения.",
            Accent = "muted", BodySize = 18,
        });
        return doc;
    }

    public static MapDocument SiaPlcWeather()
    {
        var doc = new MapDocument
        {
            Title = "Погода по команде", Subtitle = "SiaPLC-FBD-Mini → SiaPLC-HMI-Mini · учебный пример",
            Width = 1560, Height = 880,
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

    /// <summary>Ранний плакат-каталог элементов; остаётся приватным черновиком, стартовый холст — ниже.</summary>
    private static MapDocument DemoPosterReference()
    {
        var doc = new MapDocument
        {
            Title = "SiaPLC-Map · демо-холст",
            Subtitle = "Большой пример тематической схемы: карточки, FBD и стрелки",
            Width = 3000,
            Height = 2000,
            Grid = 20,
        };
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-title", Kind = "role", X = 90, Y = 70, W = 1250, H = 210, Accent = "orange",
            Title = "SiaPLC-Map · демо-холст",
            Body = "Большой лист 3000 × 2000 мм. Здесь собраны все типы карточек, стрелки и элементы — всё можно двигать, менять и удалять.",
            Footer = "ДЕМО-ПРИМЕР · ТЕМАТИЧЕСКАЯ СХЕМА", TitleSize = 46, BodySize = 22,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-arrow", Kind = "arrow", X = 1430, Y = 105, W = 400, H = 72, Accent = "purple",
            Title = "Стрелка-указатель", TitleSize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-badge", Kind = "badge", X = 2540, Y = 68, W = 370, H = 46, Accent = "green",
            Title = "ДЕМО-ПРИМЕР", TitleSize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-intro", Kind = "note", X = 2080, Y = 140, W = 830, H = 120, Accent = "muted",
            Body = "Это стартовый демо-пример. Потяните любую карточку, измените текст или удалите лишнее — холст полностью редактируемый.",
            BodySize = 20,
        });

        doc.Nodes.Add(new MapNode
        {
            Id = "demo-row1-heading", Kind = "heading", X = 90, Y = 310, W = 2820, H = 44, Accent = "orange",
            Title = "1 · КАРТОЧКИ, РОЛИ, ЭТАПЫ И ГРУППЫ", TitleSize = 28,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-role", Kind = "role", X = 90, Y = 390, W = 520, H = 260, Accent = "orange",
            Title = "Роль · Оператор",
            Body = "Видит состояние линии, запускает смену и подтверждает готовность.",
            Footer = "ПОЛЬЗОВАТЕЛЬ", TitleSize = 32, BodySize = 21,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-stage", Kind = "stage", X = 650, Y = 390, W = 520, H = 260, Accent = "blue",
            Title = "Этап 1 · Запуск",
            Body = "Проверка датчиков, прогрев и разрешение на работу.",
            Footer = "ПОСЛЕДОВАТЕЛЬНОСТЬ", TitleSize = 32, BodySize = 21,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-container", Kind = "container", X = 1210, Y = 390, W = 600, H = 370, Accent = "purple",
            Title = "Контейнер · Пульт", Badge = "ГРУППА", TitleSize = 30,
            Children = { "demo-dashboard", "demo-alarm" },
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-dashboard", Kind = "card", X = 1245, Y = 480, W = 250, H = 195, Accent = "green",
            Title = "Показания", Body = "Температура\nДавление\nРасход", Footer = "ТЕЛЕМЕТРИЯ", TitleSize = 26, BodySize = 19,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-alarm", Kind = "card", X = 1525, Y = 480, W = 250, H = 195, Accent = "red",
            Title = "Тревоги", Body = "Порог\nАвария\nКвитанция", Footer = "СИГНАЛЫ", TitleSize = 26, BodySize = 19,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-row1-note", Kind = "note", X = 1850, Y = 390, W = 1060, H = 120, Accent = "muted",
            Body = "Заметка без рамки поясняет смысл рядом с карточками. В контейнере — две дочерние карточки: двигайте их вместе с группой или по отдельности.",
            BodySize = 20,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-chip", Kind = "chip", X = 1850, Y = 535, W = 480, H = 52, Accent = "blue",
            Title = "Чип · линия связи", TitleSize = 20,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-row1-badge", Kind = "badge", X = 2360, Y = 537, W = 260, H = 48, Accent = "orange",
            Title = "БЕЙДЖ", TitleSize = 18,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-recipe", Kind = "card", X = 1850, Y = 620, W = 1060, H = 170, Accent = "green",
            Title = "Карточка · Рецепт партии",
            Body = "Температура, время выдержки и давление — пример обычной карточки с заголовком, текстом и акцентом.",
            Footer = "КАРТОЧКА", TitleSize = 30, BodySize = 21,
        });

        doc.Nodes.Add(new MapNode
        {
            Id = "demo-row2-heading", Kind = "heading", X = 90, Y = 860, W = 2820, H = 44, Accent = "blue",
            Title = "2 · FBD-БЛОКИ И КРУГЛЫЕ ВЫВОДЫ", TitleSize = 28,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd1", Kind = "fbd", X = 150, Y = 990, W = 440, H = 300, Accent = "orange",
            Title = "ПУСК", TitleSize = 36, FbdLeftPins = 3, FbdRightPins = 1,
            FbdLeftLabels = "Питание\nДатчик\nКнопка", FbdRightLabels = "Разрешение",
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd2", Kind = "fbd", X = 720, Y = 1010, W = 400, H = 260, Accent = "blue",
            Title = "НАСОС", TitleSize = 36, FbdLeftPins = 3, FbdRightPins = 2,
            FbdLeftLabels = "Пуск\nСтоп\nАвто", FbdRightLabels = "Мотор\nПоток",
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd3", Kind = "fbd", X = 1250, Y = 990, W = 420, H = 300, Accent = "green",
            Title = "КЛАПАН", TitleSize = 36, FbdLeftPins = 3, FbdRightPins = 1,
            FbdLeftLabels = "Открыть\nЗакрыть\nАвария", FbdRightLabels = "Поток",
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd-info", Kind = "card", X = 1870, Y = 990, W = 1040, H = 300, Accent = "purple",
            Title = "FBD — настраиваемая имитация",
            Body = "Название, количество выводов, подписи, ширина и высота настраиваются справа. Кружки — активные порты: клик по одному начинает стрелку, клик по кружку другого FBD её завершает. Логика не исполняется.",
            Footer = "НЕ ИСПОЛНЯЕМЫЙ ЭЛЕМЕНТ", TitleSize = 34, BodySize = 22,
        });

        doc.Nodes.Add(new MapNode
        {
            Id = "demo-row3-heading", Kind = "heading", X = 90, Y = 1510, W = 2820, H = 44, Accent = "green",
            Title = "3 · ЧТО МОЖНО СДЕЛАТЬ", TitleSize = 28,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-tip1", Kind = "stage", X = 90, Y = 1600, W = 880, H = 300, Accent = "orange",
            Title = "Двигайте и меняйте",
            Body = "Перетащите любую карточку. Стрелки автоматически обходят препятствия по свободным коридорам. Размеры шрифта меняются кнопками − и +.",
            Footer = "РЕДАКТОР", TitleSize = 34, BodySize = 22,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-tip2", Kind = "stage", X = 1020, Y = 1600, W = 880, H = 300, Accent = "blue",
            Title = "Настройте FBD",
            Body = "Выберите FBD: справа задайте название, число выводов слева и справа, их подписи, ширину и высоту. Кружки — активные порты для стрелок.",
            Footer = "ЭЛЕМЕНТЫ", TitleSize = 34, BodySize = 22,
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-tip3", Kind = "stage", X = 1950, Y = 1600, W = 960, H = 300, Accent = "green",
            Title = "Соберите свой холст",
            Body = "Лишнее удалите. «Очистить холст» уберёт всё, а новый можно начать с шаблона или открыть сохранённую схему.",
            Footer = "СТАРТ", TitleSize = 34, BodySize = 22,
        });

        doc.Links.Add(new MapLink { Id = "demo-link-role-stage", From = "demo-role", To = "demo-stage", Color = "orange" });
        doc.Links.Add(new MapLink { Id = "demo-link-stage-group", From = "demo-stage", To = "demo-container", Color = "blue", Style = "dashed" });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-fbd1-fbd2", From = "demo-fbd1", To = "demo-fbd2", FromSide = "right", ToSide = "left",
            FromPin = 0, ToPin = 1, Color = "orange",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-fbd2-fbd3", From = "demo-fbd2", To = "demo-fbd3", FromSide = "right", ToSide = "left",
            FromPin = 0, ToPin = 0, Color = "green",
        });
        return doc;
    }

    /// <summary>
    /// Стартовый демо-холст 3000×2000 мм: связный учебный сценарий «Погода управляет поливом».
    /// Пять состояний погоды, датчики, три настраиваемых FBD в контейнере, насос и стрелки,
    /// включая привязку к круглым выводам. Все объекты — обычные редактируемые узлы.
    /// </summary>
    public static MapDocument DemoExample()
    {
        var doc = new MapDocument
        {
            Title = "Погода управляет поливом",
            Subtitle = "SiaPLC-Map · демо-схема: погодные датчики, FBD-условия и насос",
            Width = 3000,
            Height = 2000,
            Grid = 20,
            LinkThickness = LinkThicknessSettings.FromKey("bold"),
        };
        void Add(string id, string kind, double x, double y, double w, double h, string accent,
            string title = "", string body = "", string footer = "", double titleSize = 0, double bodySize = 0)
        {
            doc.Nodes.Add(new MapNode
            {
                Id = id, Kind = kind, X = x, Y = y, W = w, H = h, Accent = accent,
                Title = title, Body = body, Footer = footer, TitleSize = titleSize, BodySize = bodySize,
            });
        }

        // Шапка: тема погоды и текущие показания станции.
        Add("demo-title", "role", 90, 70, 1340, 230, "orange", "ПОГОДА УПРАВЛЯЕТ ПОЛИВОМ",
            "Учебный сценарий: прогноз и датчики, три FBD-условия и насос. Здесь всё — обычные редактируемые блоки.",
            "SiaPLC-Map · ДЕМО-СХЕМА · ПОГОДНАЯ СТАНЦИЯ", 52, 24);
        Add("demo-now", "card", 1480, 70, 1430, 230, "blue", "СЕЙЧАС +31 °C · ЯСНО",
            "Влажность 38% · ветер 2 м/с · дождя нет",
            "ПОГОДНАЯ СТАНЦИЯ · ДАННЫЕ ОНЛАЙН", 46, 24);

        // Пять состояний погоды: цветные подписи и карточки-этапы.
        Add("demo-forecast-heading", "heading", 90, 345, 1720, 44, "blue", "ПРОГНОЗ НА ДЕНЬ · ПЯТЬ СОСТОЯНИЙ ПОГОДЫ", "", "", 28);
        var tags = new (string id, string kind, string text, string accent, double x, double w)[]
        {
            ("demo-tag-sun", "chip", "ЯСНО", "orange", 1850, 190),
            ("demo-tag-cloudy", "chip", "ОБЛАЧНО", "blue", 2058, 270),
            ("demo-tag-rain", "chip", "ДОЖДЬ", "purple", 2346, 220),
            ("demo-tag-storm", "badge", "ГРОЗА", "red", 2584, 170),
            ("demo-tag-rainbow", "chip", "РАДУГА", "green", 2772, 138),
        };
        foreach (var t in tags)
            Add(t.id, t.kind, t.x, 348, t.w, 44, t.accent, t.text, "", "", 18);

        var forecast = new (string id, string title, string body, string footer, string accent)[]
        {
            ("demo-weather-sun", "ЯСНО", "+31 °C\nВетер 2 м/с\nВлажность 38%", "ПОГОДА · СЕЙЧАС", "orange"),
            ("demo-weather-cloudy", "ОБЛАЧНО", "+27 °C\nВетер 3 м/с\nВлажность 46%", "ПЕРЕМЕННАЯ ОБЛАЧНОСТЬ", "blue"),
            ("demo-weather-rain", "ДОЖДЬ", "+22 °C\nОсадки 4 мм\nВетер 5 м/с", "ДОЖДЬ · ВЕРОЯТНОСТЬ 70%", "purple"),
            ("demo-weather-storm", "ГРОЗА", "+20 °C\nПорывы 12 м/с\nГроза и ливень", "ОПАСНАЯ ПОГОДА", "red"),
            ("demo-weather-rainbow", "РАДУГА", "+24 °C\nПосле дождя\nВидимость 10 км", "ЯВЛЕНИЕ ПОСЛЕ ДОЖДЯ", "green"),
        };
        for (int i = 0; i < forecast.Length; i++)
        {
            var f = forecast[i];
            Add(f.id, "stage", 90 + i * 572, 430, 532, 235, f.accent, f.title, f.body, f.footer, 36, 22);
        }

        // FBD-логика: два простых условия и итоговый блок с четырьмя входами.
        Add("demo-logic-heading", "heading", 90, 735, 2820, 44, "orange", "FBD-ЛОГИКА ПОЛИВА · ТРИ УСЛОВИЯ ДЛЯ ОДНОГО РЕШЕНИЯ", "", "", 28);
        Add("demo-container", "container", 620, 805, 1490, 750, "purple", "FBD-КОНТЕЙНЕР · ЛОГИКА ПОЛИВА", "", "", 32);
        doc.Nodes[^1].Badge = "ГРУППА";
        doc.Nodes[^1].Children = new List<string> { "demo-fbd1", "demo-fbd2", "demo-fbd3" };
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd1", Kind = "fbd", X = 720, Y = 915, W = 440, H = 280, Accent = "orange",
            Title = "ЖАРА", TitleSize = 40, FbdLeftPins = 3, FbdRightPins = 1, FbdPinRadius = 10, FbdPinSpacing = 96, LabelSize = 13,
            FbdLeftLabels = "Температура\nПорог 30°\nГистерезис", FbdRightLabels = "Жарко",
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd2", Kind = "fbd", X = 720, Y = 1225, W = 440, H = 260, Accent = "blue",
            Title = "СУХО", TitleSize = 40, FbdLeftPins = 3, FbdRightPins = 1, FbdPinRadius = 16, FbdPinSpacing = 64, LabelSize = 15, FbdTitleOffsetY = -120, FbdTitlePlate = true,
            FbdLeftLabels = "Влажность\nПорог 40%\nПочва", FbdRightLabels = "Сухо",
        });
        doc.Nodes.Add(new MapNode
        {
            Id = "demo-fbd3", Kind = "fbd", X = 1480, Y = 970, W = 520, H = 420, Accent = "green",
            Title = "ПОЛИВ", TitleSize = 42, FbdLeftPins = 4, FbdRightPins = 1, FbdPinRadius = 14, FbdPinSpacing = 104, LabelSize = 16,
            FbdLeftLabels = "Жарко\nСухо\nНет дождя\nРучной пуск", FbdRightLabels = "Насос",
        });

        // Погодные датчики слева и результат работы логики справа.
        Add("demo-sensor-temp", "card", 90, 915, 440, 220, "orange", "ДАТЧИК ТЕМПЕРАТУРЫ",
            "+31 °C\nПорог 30 °C\nГистерезис 2 °C", "ВХОД · ТЕМПЕРАТУРА", 30, 22);
        Add("demo-sensor-humidity", "card", 90, 1175, 440, 220, "blue", "ДАТЧИК ВЛАЖНОСТИ",
            "38 %\nПорог 40 %\nПочва сухая", "ВХОД · ВЛАЖНОСТЬ", 30, 22);
        Add("demo-sensor-rain", "card", 90, 1435, 440, 200, "purple", "ДАТЧИК ДОЖДЯ",
            "Осадков нет\nЧаша сухая", "ВХОД · ДОЖДЬ", 30, 22);
        Add("demo-actuator", "card", 2270, 1035, 640, 320, "green", "НАСОС ПОЛИВА",
            "Решение принято:\nжарко + сухо + дождя нет.\nНасос работает 12 минут.", "ВЫХОД · РЕЛЕ 1", 40, 24);
        Add("demo-fbd-info", "note", 2270, 1395, 640, 160, "muted",
            body: "FBD — настраиваемая имитация для рисунка. Название, выводы, подписи, ширина и высота меняются справа. Логика не исполняется.",
            bodySize: 20);

        // Нижний итог сценария и отдельная стрелка-указатель.
        Add("demo-arrow", "arrow", 90, 1755, 560, 86, "purple", "Насос получил команду", "", "", 18);
        Add("demo-result", "role", 710, 1735, 2200, 190, "green", "ПОЛИВ ВКЛЮЧЁН",
            "Жара +31 °C, влажность 38%, дождя нет. Все три условия совпали. Измените погоду или порог — схема подскажет другое решение.",
            "ДЕМО-СЦЕНАРИЙ · ВСЁ РЕДАКТИРУЕТСЯ", 44, 24);

        doc.Links.Add(new MapLink
        {
            Id = "demo-link-temp", From = "demo-sensor-temp", To = "demo-fbd1", FromSide = "right", ToSide = "left",
            ToPin = 0, Color = "orange",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-humidity", From = "demo-sensor-humidity", To = "demo-fbd2", FromSide = "right", ToSide = "left",
            ToPin = 0, Color = "blue",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-rain", From = "demo-sensor-rain", To = "demo-fbd3", FromSide = "right", ToSide = "left",
            ToPin = 2, Color = "blue",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-fbd1-fbd3", From = "demo-fbd1", To = "demo-fbd3", FromSide = "right", ToSide = "left",
            FromPin = 0, ToPin = 0, Color = "orange",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-fbd2-fbd3", From = "demo-fbd2", To = "demo-fbd3", FromSide = "right", ToSide = "left",
            FromPin = 0, ToPin = 1, Color = "blue",
        });
        doc.Links.Add(new MapLink
        {
            Id = "demo-link-pump", From = "demo-fbd3", To = "demo-actuator", FromSide = "right", ToSide = "left",
            FromPin = 0, Color = "green", Label = "насос", LabelSize = 16,
        });
        return doc;
    }
}
