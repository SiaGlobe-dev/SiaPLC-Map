/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
namespace SiaPLC.Map.Services;

/// <summary>Расписание автоповтора кнопок −/+: короткое удержание переходит в ускоряющиеся шаги.</summary>
public static class HoldRepeat
{
    public const int InitialDelayMs = 350;
    public const int FirstIntervalMs = 80;
    public const int MinimumIntervalMs = 35;

    /// <summary>Пауза после первого шага до второго; далее шаг ускоряется до нижнего предела.</summary>
    public static int IntervalAfter(int repeats) => Math.Max(MinimumIntervalMs, FirstIntervalMs - Math.Max(0, repeats) * 5);
}
