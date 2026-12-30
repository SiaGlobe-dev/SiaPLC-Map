/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Text;
using System.Text.Json;

namespace SiaPLC.Map.Services;

/// <summary>Именованные размеры холста пользователя. Хранятся отдельно от документа и переживают перезапуск.</summary>
public sealed class CanvasPresetStore
{
    private sealed class PresetFile
    {
        public string Schema { get; set; } = "siaglobe.map-canvas-presets/1";
        public List<CanvasFormat> Presets { get; set; } = new();
    }

    public string FilePath { get; }
    public List<CanvasFormat> Saved { get; } = new();

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SiaGlobe", "SiaPLC-Map", "canvas-presets.json");

    public CanvasPresetStore(string? filePath = null)
    {
        FilePath = filePath ?? DefaultFilePath;
        Load();
    }

    private void Load()
    {
        Saved.Clear();
        if (!File.Exists(FilePath)) return;
        try
        {
            var file = JsonSerializer.Deserialize<PresetFile>(File.ReadAllText(FilePath, Encoding.UTF8));
            if (file is null || file.Schema != "siaglobe.map-canvas-presets/1") return;
            foreach (var p in file.Presets)
            {
                if (string.IsNullOrWhiteSpace(p.Name) || !double.IsFinite(p.Width) || !double.IsFinite(p.Height)) continue;
                Saved.Add(new CanvasFormat
                {
                    Id = string.IsNullOrWhiteSpace(p.Id) ? "user-" + Guid.NewGuid().ToString("N")[..8] : p.Id,
                    Name = p.Name.Trim(), IsUserPreset = true,
                    Width = Math.Clamp(p.Width, CanvasFormats.MinWidth, CanvasFormats.MaxSide),
                    Height = Math.Clamp(p.Height, CanvasFormats.MinHeight, CanvasFormats.MaxSide),
                });
            }
        }
        catch (Exception ex) { Logging.Write("canvas presets load: " + ex.Message); Saved.Clear(); }
    }

    /// <summary>Сохраняет размер под именем; одноимённый пресет обновляется, а не дублируется.</summary>
    public CanvasFormat Save(string name, double width, double height)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) throw new ArgumentException("preset_name_empty");
        if (name.Length > 48) name = name[..48];
        if (!double.IsFinite(width) || !double.IsFinite(height)) throw new ArgumentException("preset_size_invalid");
        var existing = Saved.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        var format = new CanvasFormat
        {
            Id = existing?.Id ?? "user-" + Guid.NewGuid().ToString("N")[..8], Name = name, IsUserPreset = true,
            Width = Math.Clamp(width, CanvasFormats.MinWidth, CanvasFormats.MaxSide),
            Height = Math.Clamp(height, CanvasFormats.MinHeight, CanvasFormats.MaxSide),
        };
        if (existing is not null) Saved.Remove(existing);
        Saved.Add(format);
        Persist();
        return format;
    }

    public bool Remove(string id)
    {
        int index = Saved.FindIndex(p => p.Id == id);
        if (index < 0) return false;
        Saved.RemoveAt(index);
        Persist();
        return true;
    }

    private void Persist()
    {
        string? dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string json = JsonSerializer.Serialize(new PresetFile { Presets = Saved }, new JsonSerializerOptions { WriteIndented = true });
        string temp = FilePath + ".tmp";
        File.WriteAllText(temp, json, new UTF8Encoding(false));
        File.Move(temp, FilePath, true);
    }
}
