/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text.Json;
using SiaPLC.Map.Models;

namespace SiaPLC.Map.Services;

/// <summary>Чтение и запись документа схемы. Только JSON-данные, без сценариев и исполняемых частей.</summary>
public static class MapStorage
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly JsonSerializerOptions Compact = new()
    {
        WriteIndented = false, PropertyNameCaseInsensitive = true,
    };

    public static string Serialize(MapDocument doc) => JsonSerializer.Serialize(doc, Compact);
    public static MapDocument? Deserialize(string json) => JsonSerializer.Deserialize<MapDocument>(json, Options);
    public static MapDocument Clone(MapDocument doc) => Deserialize(Serialize(doc))!;

    public static string DefaultMapPath => Path.Combine(AppContext.BaseDirectory, "maps", "current.map.json");

    public static void Save(MapDocument doc, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("path");
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string temp = path + ".tmp";
        string json = JsonSerializer.Serialize(doc, Options) + "\n";
        File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));
        File.Move(temp, path, true);
    }

    public static MapDocument Load(string path)
    {
        string json = File.ReadAllText(path);
        MapDocument? doc = Deserialize(json);
        if (doc is null) throw new InvalidDataException("empty document");
        if (doc.Format != "siaglobe/thematic-map/1") throw new InvalidDataException("format: " + doc.Format);
        doc.Width = Math.Clamp(doc.Width, CanvasFormats.MinWidth, CanvasFormats.MaxSide);
        doc.Height = Math.Clamp(doc.Height, CanvasFormats.MinHeight, CanvasFormats.MaxSide);
        doc.Grid = Math.Clamp(doc.Grid, 4, 100);
        doc.LinkThickness = LinkThicknessSettings.Normalize(doc.LinkThickness);
        doc.Nodes ??= new();
        doc.Links ??= new();
        foreach (var n in doc.Nodes)
        {
            n.Children ??= new();
            // Старые три жёстких FBD-типа превращаются в один настраиваемый FBD без AND/OR/NOT.
            string oldKind = n.Kind;
            if (oldKind is "fbd-and" or "fbd-or" or "fbd-not")
            {
                n.Kind = "fbd";
                n.FbdLeftPins ??= oldKind == "fbd-not" ? 1 : FbdSettings.DefaultLeftPins;
                n.FbdRightPins ??= FbdSettings.DefaultRightPins;
                if (n.Title is "AND" or "OR" or "NOT") n.Title = "FBD";
            }
            else n.Kind = MapKinds.Node.Contains(n.Kind) ? n.Kind : "card";
            if (FbdSettings.IsFbdKind(n.Kind) && n.FbdPinRadius is not null) n.FbdPinRadius = FbdSettings.PinRadius(n);
            if (FbdSettings.IsFbdKind(n.Kind) && n.FbdPinSpacing is not null)
            {
                double spacing = n.FbdPinSpacing.Value;
                n.FbdPinSpacing = double.IsFinite(spacing) && spacing > 0 ? FbdSettings.ClampPinSpacing(n, spacing) : null;
            }
            if (FbdSettings.IsFbdKind(n.Kind) && n.FbdTitleOffsetY is not null) n.FbdTitleOffsetY = FbdSettings.ClampTitleOffset(n, n.FbdTitleOffsetY.Value);
        }
        return doc;
    }
}
