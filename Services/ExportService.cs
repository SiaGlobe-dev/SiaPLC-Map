/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Net;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SiaGlobe.UI.Kit.Theming;
using SiaPLC.Map.Models;
using SiaPLC.Map.Rendering;
using SkiaSharp;

namespace SiaPLC.Map.Services;

/// <summary>Чистый холст для экспорта: та же отрисовка, что на экране, но без сетки и выделения.</summary>
public sealed class DiagramSurface : Control
{
    public required MapDocument Document { get; init; }
    public required SiaThemeSpec Spec { get; init; }
    public required string ThemeName { get; init; }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        DiagramRenderer.Draw(context, Document, Spec, ThemeName, null, null, false, false);
    }
}

public static class ExportService
{
    public static readonly string[] Formats = { "png", "webp", "svg", "pdf" };

    public static void Export(string path, string format, MapDocument doc, SiaThemeSpec theme, string themeName)
    {
        format = (format ?? "png").ToLowerInvariant();
        if (!Formats.Contains(format)) throw new NotSupportedException(format);
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string pngPath = format == "png" ? path : Path.Combine(Path.GetTempPath(), "siaplc-map-export-" + Guid.NewGuid().ToString("N") + ".png");
        try
        {
            RenderPng(pngPath, doc, theme, themeName);
            if (format == "png") return;
            byte[] png = File.ReadAllBytes(pngPath);
            switch (format)
            {
                case "webp": SaveWebP(png, path); break;
                case "pdf": SavePdf(png, path, doc); break;
                case "svg": SaveSvg(png, path, doc); break;
            }
        }
        finally { if (pngPath != path) try { File.Delete(pngPath); } catch { } }
    }

    public static void RenderPng(string path, MapDocument doc, SiaThemeSpec theme, string themeName)
    {
        int w = Math.Max(1, (int)Math.Round(doc.Width)), h = Math.Max(1, (int)Math.Round(doc.Height));
        var surface = new DiagramSurface { Document = doc, Spec = theme, ThemeName = themeName, Width = w, Height = h };
        surface.Measure(new Size(w, h));
        surface.Arrange(new Rect(0, 0, w, h));
        using var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        bitmap.Render(surface);
        bitmap.Save(path, new PngBitmapEncoderOptions());
    }

    private static void SaveWebP(byte[] png, string path)
    {
        using var bmp = SKBitmap.Decode(png) ?? throw new InvalidDataException("PNG decode failed");
        using var image = SKImage.FromBitmap(bmp);
        using var data = image.Encode(SKEncodedImageFormat.Webp, 92) ?? throw new InvalidOperationException("WebP encoder unavailable");
        using var fs = File.Create(path);
        data.SaveTo(fs);
    }

    private static void SavePdf(byte[] png, string path, MapDocument doc)
    {
        using var bmp = SKBitmap.Decode(png) ?? throw new InvalidDataException("PNG decode failed");
        // Размеры документа — миллиметры. В PDF страница задаётся в пунктах (1/72 дюйма).
        float pageW = (float)CanvasFormats.MillimetersToPoints(doc.Width);
        float pageH = (float)CanvasFormats.MillimetersToPoints(doc.Height);
        var metadata = new SKDocumentPdfMetadata
        {
            Title = doc.Title ?? "", Author = "Elena Me · SiaGlobe", Subject = doc.Subtitle ?? "",
            Creator = "SiaPLC-Map", Producer = "SiaGlobe / SkiaSharp", Creation = DateTime.Now, Modified = DateTime.Now,
        };
        using var pdf = SKDocument.CreatePdf(path, metadata) ?? throw new InvalidOperationException("PDF writer unavailable");
        var canvas = pdf.BeginPage(pageW, pageH);
        canvas.Save();
        canvas.Scale(pageW / bmp.Width, pageH / bmp.Height);
        canvas.DrawBitmap(bmp, 0, 0);
        canvas.Restore();
        pdf.EndPage();
        pdf.Close();
    }

    private static void SaveSvg(byte[] png, string path, MapDocument doc)
    {
        // SVG несёт точный растровый слепок тематического холста: шрифты и тени не «поедут» на чужом ПК.
        string b64 = Convert.ToBase64String(png);
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"{doc.Width.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}mm\" height=\"{doc.Height.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}mm\" viewBox=\"0 0 {doc.Width.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} {doc.Height.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}\" role=\"img\">\n");
        sb.Append("  <title>").Append(WebUtility.HtmlEncode(doc.Title)).Append("</title>\n");
        sb.Append("  <desc>").Append(WebUtility.HtmlEncode(doc.Subtitle ?? "")).Append("</desc>\n");
        sb.Append("  <image x=\"0\" y=\"0\" width=\"").Append(doc.Width.ToString(System.Globalization.CultureInfo.InvariantCulture))
          .Append("\" height=\"").Append(doc.Height.ToString(System.Globalization.CultureInfo.InvariantCulture))
          .Append("\" href=\"data:image/png;base64,").Append(b64).Append("\" />\n</svg>\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}
