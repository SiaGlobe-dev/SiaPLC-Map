/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using SiaPLC.Map.Models;

namespace SiaPLC.Map.Services;

/// <summary>Фактические размеры шрифта блоков и шаг кнопок −/+ в свойствах.</summary>
public static class FontSizing
{
    public const double MinSize = 8;
    public const double TitleMax = 96;
    public const double BodyMax = 72;
    public const double LabelMax = 48;
    public const double Step = 1;

    public static double TitleDefault(string kind) => kind switch
    {
        "container" => 32,
        "chip" => 15,
        "heading" => 17,
        "badge" => 14,
        "role" => 24,
        "stage" => 21,
        "arrow" => 15,
        "fbd" or "fbd-and" or "fbd-or" or "fbd-not" => 24,
        _ => 19,
    };

    public const double BodyDefault = 16;
    public const double LinkLabelDefault = 13;

    public static double EffectiveTitle(MapNode n) => n.TitleSize > 0 ? n.TitleSize : TitleDefault(n.Kind);
    public static double EffectiveBody(MapNode n) => n.BodySize > 0 ? n.BodySize : BodyDefault;
    /// <summary>Подписи контактов FBD, подвалы карточек, бейдж контейнера.</summary>
    public static double LabelDefault(string kind) => kind switch
    {
        "fbd" or "fbd-and" or "fbd-or" or "fbd-not" => 12,
        "container" => 13,
        _ => 12,
    };
    public static double EffectiveLabel(MapNode n) => n.LabelSize > 0 ? n.LabelSize : LabelDefault(n.Kind);
    public static double EffectiveLinkLabel(MapLink link) => link.LabelSize > 0 ? link.LabelSize : LinkLabelDefault;

    /// <summary>Один щелчок меняет размер на 1 px и не выходит за допустимые пределы.</summary>
    public static double StepSize(double current, double delta, double min, double max)
    {
        double value = double.IsFinite(current) ? Math.Round(current) : min;
        return Math.Clamp(value + delta, min, max);
    }
}
