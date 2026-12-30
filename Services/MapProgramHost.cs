/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using SiaGlobe.UI.Kit.Contracts;

namespace SiaPLC.Map.Services;

/// <summary>Словарь штатной оболочки SiaGlobe.UI.Kit: только внешние lang-kit/*.json.</summary>
public sealed class KitStrings
{
    public static KitStrings Instance { get; } = new();
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.OrdinalIgnoreCase);
    private string _language = "ru";
    public void Initialize(string dir)
    {
        _tables.Clear();
        foreach (string code in new[] { "ru", "en", "zh" })
        {
            string p = Path.Combine(dir, code + ".json");
            if (!File.Exists(p)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(p));
                var t = new Dictionary<string, string>(StringComparer.Ordinal);
                if (doc.RootElement.TryGetProperty("strings", out var s))
                    foreach (var prop in s.EnumerateObject()) t[prop.Name] = prop.Value.GetString() ?? prop.Name;
                _tables[code] = t;
            }
            catch { }
        }
    }
    public void SetLanguage(string code) { code = (code ?? "").Trim().ToLowerInvariant(); if (_tables.ContainsKey(code)) _language = code; }
    public string Get(string key)
    {
        if (_tables.TryGetValue(_language, out var t) && t.TryGetValue(key, out var v)) return v;
        if (_tables.TryGetValue("ru", out var ru) && ru.TryGetValue(key, out var r)) return r;
        return key;
    }
}

/// <summary>Словарь прикладной части: lang/{ru,en,zh}.json, ключ strings.</summary>
public sealed class MapStrings
{
    public static MapStrings Instance { get; } = new();
    private readonly Dictionary<string, Dictionary<string, string>> _tables = new(StringComparer.OrdinalIgnoreCase);
    private string _language = "ru";
    public string Language => _language;
    public void Initialize(string dir)
    {
        _tables.Clear();
        foreach (string code in new[] { "ru", "en", "zh" })
        {
            string p = Path.Combine(dir, code + ".json");
            if (!File.Exists(p)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(p));
                var t = new Dictionary<string, string>(StringComparer.Ordinal);
                if (doc.RootElement.TryGetProperty("strings", out var s))
                    foreach (var prop in s.EnumerateObject()) t[prop.Name] = prop.Value.GetString() ?? prop.Name;
                _tables[code] = t;
            }
            catch { }
        }
    }
    public void SetLanguage(string code) { code = (code ?? "").Trim().ToLowerInvariant(); if (_tables.ContainsKey(code)) _language = code; }
    public string Get(string key)
    {
        if (_tables.TryGetValue(_language, out var t) && t.TryGetValue(key, out var v)) return v;
        if (_tables.TryGetValue("ru", out var ru) && ru.TryGetValue(key, out var r)) return r;
        return key;
    }
    public string Format(string key, params object[] args)
    {
        try { return string.Format(CultureInfo.InvariantCulture, Get(key), args); } catch { return Get(key); }
    }
    public string T(string key) => Get(key);
}

public sealed class MapProgramHost : ISiaProgramHost
{
    public static Func<string, string?>? CommandHandler { get; set; }
    public string ApplicationId => "SiaPLC-Map";
    public string Version => typeof(MapProgramHost).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
    public string BuildMode
    {
        get
        {
#if DEBUG
            return "debug";
#else
            return "release";
#endif
        }
    }
    public string BuildTime
    {
        get
        {
            try { return File.GetLastWriteTime(Environment.ProcessPath ?? typeof(MapProgramHost).Assembly.Location).ToString("dd.MM.yyyy HH:mm"); }
            catch { return "—"; }
        }
    }
    public string BookNumber => "SiaPLC-Map";
    public string GetText(string key) => KitStrings.Instance.Get(key);
    public string FormatText(string key, params object[] args)
    {
        string f = GetText(key);
        try { return string.Format(CultureInfo.InvariantCulture, f, args); } catch { return f; }
    }
    public void SetLanguage(string language) => KitStrings.Instance.SetLanguage(language);
    public string PipeName => "siaplc.map";
    public int CommandCount => 0;
    public event Action<int>? CommandCountChanged { add { } remove { } }
    public string? ExecuteCommand(string command) => CommandHandler?.Invoke(command);
    public void WriteLog(string message) => Logging.Write("Kit: " + message);
}

public static class Logging
{
    private static readonly object Gate = new();
    public static void Write(string message)
    {
        try
        {
            lock (Gate) File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "SiaPLC-Map.log"),
                "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + message + Environment.NewLine);
        }
        catch { }
    }
}
