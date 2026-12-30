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
    public static bool IsFbdKind(string kind) => kind is "fbd" or "fbd-and" or "fbd-or" or "fbd-not";

    public static int LeftPins(MapNode n)
    {
        int fallback = n.Kind == "fbd-not" ? 1 : DefaultLeftPins;
        return Math.Clamp(n.FbdLeftPins ?? fallback, 0, MaxPins);
    }

    public static int RightPins(MapNode n) => Math.Clamp(n.FbdRightPins ?? DefaultRightPins, 0, MaxPins);

    /// <summary>Координата Y вывода: выводы равномерно распределены сверху вниз внутри карточки.</summary>
    public static double PinY(MapNode n, int index, int count)
    {
        double padY = Math.Min(22, Math.Max(9, n.H * 0.15));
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
