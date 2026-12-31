/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Composition;
using SiaPLC.Map.Services;
using SiaPLC.Map.Views;

namespace SiaPLC.Map;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string dir = AppContext.BaseDirectory;
            MapStrings.Instance.Initialize(Path.Combine(dir, "lang"));
            KitStrings.Instance.Initialize(Path.Combine(dir, "lang-kit"));
            string json;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SiaPLC.Map.ui.manifest.json")
                ?? throw new InvalidOperationException("ui.manifest.json не встроен"))
            using (var reader = new StreamReader(stream, Encoding.UTF8)) json = reader.ReadToEnd();
            var descriptor = SiaManifestLoader.Load(json);
            var host = new MapProgramHost();
            SiaUiRuntime runtime = SiaUiBootstrap.Use(descriptor, host,
                Path.Combine(dir, "ui.json"), Path.Combine(dir, "config.json"));
            runtime.ApplyToApplication();
            string[] argv = Environment.GetCommandLineArgs();
            int smoke = Array.IndexOf(argv, "--smoke-test");
            if (smoke >= 0 && smoke + 1 < argv.Length)
            {
                string outDir = argv[smoke + 1];
                bool failed = false;
                try { SelfTest.Run(outDir); }
                catch (Exception ex)
                {
                    failed = true;
                    Directory.CreateDirectory(outDir);
                    File.WriteAllText(Path.Combine(outDir, "self-test-error.txt"), ex.ToString(), new UTF8Encoding(false));
                }
                desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
                Dispatcher.UIThread.Post(() => desktop.Shutdown(failed ? 1 : 0), DispatcherPriority.Background);
                return;
            }
            var main = new MainWindow(runtime);
            desktop.MainWindow = main;
            int shot = Array.IndexOf(argv, "--window-shot");
            int commandArg = Array.IndexOf(argv, "--window-command");
            if (shot >= 0 && shot + 1 < argv.Length)
            {
                // Служебная съёмка полного окна самим приложением для витрины.
                string shotPath = argv[shot + 1];
                int themeArg = Array.IndexOf(argv, "--window-theme");
                if (themeArg >= 0 && themeArg + 1 < argv.Length) runtime.SetTheme(argv[themeArg + 1]);
                bool shotFailed = false;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    try
                    {
                        if (commandArg >= 0 && commandArg + 1 < argv.Length)
                        {
                            string command = argv[commandArg + 1];
                            string? commandResult = MapProgramHost.CommandHandler?.Invoke(command);
                            Logging.Write("window command: " + command + " -> " + (commandResult ?? "(no result)"));
                        }
                        string? shotDir = Path.GetDirectoryName(shotPath);
                        if (!string.IsNullOrEmpty(shotDir)) Directory.CreateDirectory(shotDir);
                        int w = Math.Max(1, (int)Math.Ceiling(main.ClientSize.Width)), h = Math.Max(1, (int)Math.Ceiling(main.ClientSize.Height));
                        using var bitmap = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
                        bitmap.Render(main);
                        bitmap.Save(shotPath, new PngBitmapEncoderOptions());
                        Logging.Write("window shot: " + shotPath + " " + w + "x" + h + " theme=" + runtime.State.ThemeId);
                    }
                    catch (Exception ex) { shotFailed = true; Logging.Write("window shot error: " + ex); }
                    desktop.Shutdown(shotFailed ? 1 : 0);
                };
                main.Opened += (_, _) => timer.Start();
                desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
            }
            desktop.Exit += (_, _) => MapProgramHost.CommandHandler = null;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
