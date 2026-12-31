/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text.Json.Serialization;
namespace SiaPLC.Map.Models;

/// <summary>Документ тематической схемы. Только данные, без привязки к UI и без кода.</summary>
public sealed class MapDocument
{
    public string Format { get; set; } = "siaglobe/thematic-map/1";
    public string Title { get; set; } = "Новая схема";
    public string Subtitle { get; set; } = "";
    public double Width { get; set; } = 1560;
    public double Height { get; set; } = 960;
    public bool Snap { get; set; } = true;
    public int Grid { get; set; } = 10;
    /// <summary>Толщина всех стрелок этой схемы в мм; необязательный параметр старых файлов — 2.2.</summary>
    public double LinkThickness { get; set; } = 2.2;
    public List<MapNode> Nodes { get; set; } = new();
    public List<MapLink> Links { get; set; } = new();
}

/// <summary>Тематический блок: карточка, роль, этап, контейнер, заголовок, заметка, чип или бейдж.</summary>
public sealed class MapNode
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "card";
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 280;
    public double H { get; set; } = 150;
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Footer { get; set; } = "";
    public string Badge { get; set; } = "";
    public string Accent { get; set; } = "orange";
    public double TitleSize { get; set; }
    public double BodySize { get; set; }
    /// <summary>Размер подписей контактов FBD, подвала карточки или бейджа контейнера; 0 — по умолчанию.</summary>
    public double LabelSize { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? FbdLeftPins { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? FbdRightPins { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FbdPinRadius { get; set; }
    /// <summary>Расстояние между центрами соседних кружков, мм; null — автоматическая раскладка по высоте.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FbdPinSpacing { get; set; }
    /// <summary>Вертикальный сдвиг названия FBD относительно середины карточки, мм: минус вверх, плюс вниз.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public double? FbdTitleOffsetY { get; set; }
    /// <summary>Рисовать ли плашку под названием FBD, чтобы оно читалось поверх границы или снаружи блока.</summary>
    public bool FbdTitlePlate { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? FbdLeftLabels { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? FbdRightLabels { get; set; }
    public List<string> Children { get; set; } = new();
}

/// <summary>Направленная стрелка между блоками. Без семантики исполнения.</summary>
public sealed class MapLink
{
    public string Id { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string Label { get; set; } = "";
    public string Style { get; set; } = "solid";
    public string Color { get; set; } = "orange";
    public string FromSide { get; set; } = "auto";
    public string ToSide { get; set; } = "auto";
    /// <summary>Размер текста подписи на линии; 0 — стандартные 13 px.</summary>
    public double LabelSize { get; set; }
    /// <summary>Номер вывода FBD на выбранной стороне; null — обычная привязка к стороне блока.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? FromPin { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? ToPin { get; set; }
}

public static class MapKinds
{
    /// <summary>Восемь обычных блоков, которые показаны в левой палитре.</summary>
    public static readonly string[] Blocks = { "card", "role", "stage", "container", "heading", "note", "chip", "badge" };
    /// <summary>Готовые графические элементы для схемы: указатель и имитации блоков FBD без исполняемой логики.</summary>
    public static readonly string[] Elements = { "arrow", "fbd" };
    /// <summary>Только для чтения старых документов: в палитре этих отдельных типов нет.</summary>
    public static readonly string[] LegacyFbd = { "fbd-and", "fbd-or", "fbd-not" };
    public static readonly string[] Node = Blocks.Concat(Elements).Concat(LegacyFbd).ToArray();
    public static readonly string[] Containers = { "container" };
    public static readonly string[] Accents = { "orange", "blue", "green", "red", "purple", "muted" };
    public static readonly string[] LinkColors = { "orange", "blue", "green", "red", "muted" };
    public static readonly string[] LinkStyles = { "solid", "dashed", "dotted" };
    public static readonly string[] Sides = { "auto", "right", "left", "top", "bottom" };
}
