/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Services;

/// <summary>Чистая математика масштаба и прокрутки холста — отдельно от Avalonia, проверяется smoke-тестом.</summary>
public static class ViewportMath
{
    public const double MinZoom = 0.2;
    public const double MaxZoom = 2.5;
    public const double WheelStep = 1.15;

    /// <summary>Один щелчок колеса меняет масштаб на 15%; дробные значения работают для тачпада.</summary>
    public static double ZoomByWheel(double currentZoom, double wheelDelta)
    {
        if (double.IsNaN(wheelDelta) || double.IsInfinity(wheelDelta)) return Math.Clamp(currentZoom, MinZoom, MaxZoom);
        return Math.Clamp(currentZoom * Math.Pow(WheelStep, wheelDelta), MinZoom, MaxZoom);
    }

    /// <summary>Точка документа остаётся под тем же пикселем окна после смены масштаба.</summary>
    public static double ZoomAnchorOffset(double documentCoordinate, double newZoom, double viewportCoordinate)
        => documentCoordinate * newZoom - viewportCoordinate;

    public static double ClampOffset(double desired, double contentSize, double viewportSize)
        => Math.Clamp(desired, 0, Math.Max(0, contentSize - viewportSize));

    /// <summary>Тянем мышь вправо/вниз — содержимое едет за курсором, offset уменьшается.</summary>
    public static double PanOffset(double currentOffset, double dragDeltaPixels, double contentSize, double viewportSize)
        => ClampOffset(currentOffset - dragDeltaPixels, contentSize, viewportSize);
}
