/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            desktop.Exit += (_, _) => MapProgramHost.CommandHandler = null;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
