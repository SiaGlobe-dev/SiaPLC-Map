/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Services;

/// <summary>Вариант толщины стрелок, который выбирает автор схемы.</summary>
public sealed class LinkThicknessOption
{
    public string Key { get; init; } = "";
    public double Width { get; init; }
}

/// <summary>
/// Толщина всех стрелок хранится числом в самом MapDocument и действует только на эту схему.
/// Значения также задают размер наконечника и безопасный зазор перед круглым выводом FBD.
/// </summary>
public static class LinkThicknessSettings
{
    public const double Default = 2.2;
    public static readonly LinkThicknessOption[] Options =
    {
        new() { Key = "thin", Width = 1.2 },
        new() { Key = "normal", Width = 2.2 },
        new() { Key = "bold", Width = 5.0 },
        new() { Key = "heavy", Width = 8.0 },
    };

    public static readonly string[] Keys = Options.Select(o => o.Key).ToArray();

    /// <summary>Ближайший допустимый вариант; отсутствующее или испорченное значение становится стандартным.</summary>
    public static double Normalize(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return Default;
        // Значение ранней версии выбора «Толстые 3,4 px» сохраняет смысл после усиления шкалы.
        if (Math.Abs(value - 3.4) < 0.05) return FromKey("bold");
        return Options.OrderBy(o => Math.Abs(o.Width - value)).First().Width;
    }

    public static string KeyFor(double value)
    {
        double normalized = Normalize(value);
        return Options.First(o => Math.Abs(o.Width - normalized) < 0.0001).Key;
    }

    public static double FromKey(string? key)
        => Options.FirstOrDefault(o => o.Key == key)?.Width ?? Default;

    /// <summary>Длина наконечника: растёт с толщиной, но остаётся компактной на тонких линиях.</summary>
    public static double ArrowLength(double strokeWidth) => 13.5 + strokeWidth * 0.65;

    /// <summary>Половина ширины основания наконечника.</summary>
    public static double ArrowHalfWidth(double strokeWidth) => Math.Max(6.0, 5.0 + strokeWidth * 1.1);

    /// <summary>Выбранная стрелка остаётся толще своего обычного состояния.</summary>
    public static double SelectedWidth(double baseWidth) => Math.Max(4.2, baseWidth + 1.4);

}
