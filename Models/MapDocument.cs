/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Models;

/// <summary>Документ тематической схемы. Только данные, без привязки к UI и без кода.</summary>
public sealed class MapDocument
{
    public string Format { get; set; } = "siaglobe/thematic-map/1";
    public string Title { get; set; } = "Новая тематическая схема";
    public string Subtitle { get; set; } = "";
    public string Version { get; set; } = "0.1.0 · draft";
    public string TopBadge { get; set; } = "ТЕМАТИЧЕСКАЯ СХЕМА";
    public string FooterLeft { get; set; } = "SiaGlobe © 2026 · MIT · siaplc.ru";
    public string FooterNote { get; set; } = "";
    public string FooterRight { get; set; } = "";
    public string Logo { get; set; } = "Sm";
    public double Width { get; set; } = 1560;
    public double Height { get; set; } = 960;
    public bool Snap { get; set; } = true;
    public int Grid { get; set; } = 10;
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
}

public static class MapKinds
{
    public static readonly string[] Node = { "card", "role", "stage", "container", "heading", "note", "chip", "badge" };
    public static readonly string[] Containers = { "container" };
    public static readonly string[] Accents = { "orange", "blue", "green", "red", "purple", "muted" };
    public static readonly string[] LinkColors = { "orange", "blue", "green", "red", "muted" };
    public static readonly string[] LinkStyles = { "solid", "dashed", "dotted" };
    public static readonly string[] Sides = { "auto", "right", "left", "top", "bottom" };
}
