/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Services;

/// <summary>Формат листа. Одна единица документа — один миллиметр; 2×3 м — это плакат 2000×3000 мм.</summary>
public sealed class CanvasFormat
{
    public string Id { get; init; } = "";
    public string LabelKey { get; init; } = "";
    public string Name { get; init; } = "";
    public bool IsUserPreset { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
}

public static class CanvasFormats
{
    public const double MinWidth = 300;
    public const double MinHeight = 200;
    public const double MaxSide = 10000;
    public const double MillimetersPerPoint = 25.4 / 72.0;

    public static readonly IReadOnlyList<CanvasFormat> All = new[]
    {
        new CanvasFormat { Id = "scheme", LabelKey = "cmd.canvas_scheme", Width = 1560, Height = 960 },
        new CanvasFormat { Id = "poster-2x3", LabelKey = "cmd.canvas_poster_23", Width = 2000, Height = 3000 },
        new CanvasFormat { Id = "poster-3x2", LabelKey = "cmd.canvas_poster_32", Width = 3000, Height = 2000 },
    };

    public static double MillimetersToPoints(double millimeters) => millimeters / MillimetersPerPoint;

    public static double PointsToMillimeters(double points) => points * MillimetersPerPoint;
}
