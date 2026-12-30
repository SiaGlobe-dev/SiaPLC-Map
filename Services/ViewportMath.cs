/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Services;

/// <summary>Чистая математика масштаба и прокрутки холста — отдельно от Avalonia, проверяется smoke-тестом.</summary>
public static class ViewportMath
{
    /// <summary>Пяти процентов достаточно, чтобы целиком вписать даже плакат 2×3 м в окно редактора.</summary>
    public const double MinZoom = 0.05;
    public const double MaxZoom = 2.5;
    /// <summary>Один щелчок колеса — 6%: плавнее, чем 15%, при этом тачпад с дробным delta ещё точнее.</summary>
    public const double WheelStep = 1.06;

    /// <summary>Один щелчок колеса меняет масштаб на 6%; дробные значения работают для тачпада.</summary>
    public static double ZoomByWheel(double currentZoom, double wheelDelta)
    {
        if (double.IsNaN(wheelDelta) || double.IsInfinity(wheelDelta)) return Math.Clamp(currentZoom, MinZoom, MaxZoom);
        return Math.Clamp(currentZoom * Math.Pow(WheelStep, wheelDelta), MinZoom, MaxZoom);
    }

    /// <summary>
    /// Точка документа остаётся под тем же пикселем окна после смены масштаба.
    /// Padding — невидимое рабочее поле вокруг листа, внутри которого живёт начало координат.
    /// </summary>
    public static double ZoomAnchorOffset(double documentCoordinate, double newZoom, double viewportCoordinate, double padding = 0)
        => padding + documentCoordinate * newZoom - viewportCoordinate;

    /// <summary>Центрирует лист в окне с учётом рабочего поля вокруг него.</summary>
    public static double CenterOffset(double contentSize, double viewportSize, double padding = 0)
        => padding + (contentSize - viewportSize) / 2;

    /// <summary>Масштаб, при котором весь лист помещается в окно с небольшими полями.</summary>
    public static double FitZoom(double documentWidth, double documentHeight, double viewportWidth, double viewportHeight, double margin = 32)
    {
        if (documentWidth <= 0 || documentHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0) return MaxZoom;
        return Math.Clamp(Math.Min((viewportWidth - margin) / documentWidth, (viewportHeight - margin) / documentHeight), MinZoom, MaxZoom);
    }

    public static double ClampOffset(double desired, double contentSize, double viewportSize)
        => Math.Clamp(desired, 0, Math.Max(0, contentSize - viewportSize));

    /// <summary>Тянем мышь вправо/вниз — содержимое едет за курсором, offset уменьшается.</summary>
    public static double PanOffset(double currentOffset, double dragDeltaPixels, double contentSize, double viewportSize)
        => ClampOffset(currentOffset - dragDeltaPixels, contentSize, viewportSize);
}
