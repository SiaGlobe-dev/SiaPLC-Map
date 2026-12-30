/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using SiaPLC.Map.Models;

namespace SiaPLC.Map.Services;

/// <summary>Настройки универсальной имитации FBD: выводы, подписи и пределы. Логику не исполняет.</summary>
public static class FbdSettings
{
    public const int DefaultLeftPins = 2;
    public const int DefaultRightPins = 1;
    public const int MaxPins = 12;
    public const double MinWidth = 140;
    public const double MinHeight = 80;
    public const double MaxWidth = 1600;
    public const double MaxHeight = 800;
    /// <summary>Крупные круглые выводы по умолчанию; размер можно задать отдельно у каждого FBD.</summary>
    public const double DefaultPinRadius = 10;
    public const double MinPinRadius = 4;
    public const double MaxPinRadius = 24;
    public const double PinStroke = 2.4;
    /// <summary>Свободный промежуток между остриём наконечника и внешним краем кружка, мм схемы.</summary>
    public const double PinArrowGap = 4.5;
    public const double DefaultPinSpacing = 64;
    public static bool IsFbdKind(string kind) => kind is "fbd" or "fbd-and" or "fbd-or" or "fbd-not";

    public static int LeftPins(MapNode n)
    {
        int fallback = n.Kind == "fbd-not" ? 1 : DefaultLeftPins;
        return Math.Clamp(n.FbdLeftPins ?? fallback, 0, MaxPins);
    }

    public static int RightPins(MapNode n) => Math.Clamp(n.FbdRightPins ?? DefaultRightPins, 0, MaxPins);

    /// <summary>Радиус кружка вывода этого FBD; старые документы без поля получают крупный размер по умолчанию.</summary>
    public static double PinRadius(MapNode n)
    {
        double radius = n.FbdPinRadius ?? DefaultPinRadius;
        if (!double.IsFinite(radius)) radius = DefaultPinRadius;
        return Math.Clamp(radius, MinPinRadius, MaxPinRadius);
    }

    public static double PinOuterRadius(MapNode n) => PinRadius(n) + PinStroke / 2;

    /// <summary>Расстояние от центра вывода до острия входящего наконечника.</summary>
    public static double PinTargetOffset(MapNode n) => PinOuterRadius(n) + PinArrowGap;

    private static double PinInset(MapNode n) => Math.Min(n.H / 2, Math.Max(Math.Min(22, Math.Max(9, n.H * 0.15)), PinRadius(n) + 2));

    /// <summary>Наибольший шаг, при котором крайние кружки ещё остаются внутри карточки.</summary>
    public static double MaxPinSpacing(MapNode n)
    {
        int count = Math.Max(LeftPins(n), RightPins(n));
        double span = Math.Max(0, n.H - 2 * PinInset(n));
        return count <= 1 ? span : span / (count - 1);
    }

    /// <summary>Наименьший шаг без наезда кружков друг на друга; в тесной карточке упирается в её предел.</summary>
    public static double MinPinSpacing(MapNode n)
    {
        double desired = 2 * PinRadius(n) + PinStroke + 4;
        return Math.Min(desired, MaxPinSpacing(n));
    }

    public static double ClampPinSpacing(MapNode n, double value)
        => Math.Clamp(value, MinPinSpacing(n), Math.Max(MinPinSpacing(n), MaxPinSpacing(n)));

    /// <summary>Автоматический шаг по высоте — прежнее поведение для документов без явной настройки.</summary>
    public static double AutoPinSpacing(MapNode n)
    {
        int count = Math.Max(LeftPins(n), RightPins(n));
        double span = Math.Max(0, n.H - 2 * PinInset(n));
        double auto = count <= 1 ? DefaultPinSpacing : span / (count - 1);
        return ClampPinSpacing(n, auto);
    }

    /// <summary>Действующий шаг между центрами: явный из свойств либо автоматический.</summary>
    public static double PinSpacing(MapNode n)
    {
        double value = n.FbdPinSpacing is double custom && double.IsFinite(custom) && custom > 0 ? custom : AutoPinSpacing(n);
        return ClampPinSpacing(n, value);
    }

    /// <summary>
    /// Предел сдвига названия: даже крупный заголовок остаётся внутри карточки.
    /// Оценка высоты строки намеренно с запасом, чтобы не зависеть от отрисовки в сервисе.
    /// </summary>
    public static double MaxTitleOffset(MapNode n)
        => Math.Max(0, n.H / 2 - 8 - FontSizing.EffectiveTitle(n) * 1.55 / 2);

    public static double TitleOffsetY(MapNode n)
    {
        double value = n.FbdTitleOffsetY is double custom && double.IsFinite(custom) ? custom : 0;
        return Math.Clamp(value, -MaxTitleOffset(n), MaxTitleOffset(n));
    }

    public static double ClampTitleOffset(MapNode n, double value)
        => Math.Clamp(double.IsFinite(value) ? value : 0, -MaxTitleOffset(n), MaxTitleOffset(n));

    /// <summary>Верхняя координата текста названия с учётом сдвига и защиты от выхода за карточку.</summary>
    public static double TitleY(MapNode n, double textHeight)
    {
        double centered = n.Y + (n.H - textHeight) / 2 - 1;
        double desired = centered + TitleOffsetY(n);
        double min = n.Y + 8, max = n.Y + n.H - textHeight - 8;
        return Math.Clamp(desired, min, Math.Max(min, max));
    }

    /// <summary>Координата Y вывода: выводы равномерно распределены сверху вниз внутри карточки.</summary>
    public static double PinY(MapNode n, int index, int count)
    {
        if (count > 1 && n.FbdPinSpacing is double custom && double.IsFinite(custom) && custom > 0)
        {
            // Явный шаг: группа выводов этой стороны центрируется по высоте карточки.
            double spacing = PinSpacing(n);
            double start = n.Y + n.H / 2 - spacing * (count - 1) / 2;
            return start + spacing * index;
        }
        double padY = PinInset(n);
        return count <= 1 ? n.Y + n.H / 2 : n.Y + padY + (n.H - padY * 2) * index / (count - 1);
    }

    /// <summary>Подписи задаются текстом: одна строка — один вывод сверху вниз.</summary>
    public static string[] Labels(string? text)
        => string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : text.Replace("\r", "").Split('\n').Select(s => s.Trim()).ToArray();

    public static string LabelAt(string? text, int index)
    {
        var labels = Labels(text);
        return index >= 0 && index < labels.Length ? labels[index] : "";
    }
}
