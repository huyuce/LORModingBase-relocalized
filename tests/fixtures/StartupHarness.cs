using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public static class StartupHarness
{
    private static int passed;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        passed++;
        Console.WriteLine("PASS: " + message);
    }

    private static void Capture(Window window, string path)
    {
        window.UpdateLayout();
        var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Create(path)) encoder.Save(stream);
    }

    public static void Run(string applicationPath, string gameRoot, string output, string scenario)
    {
        Directory.CreateDirectory(output);
        // 每种启动情形使用独立进程和配置，保留真实用户配置及存档。
        var assembly = Assembly.LoadFrom(applicationPath);
        Application.ResourceAssembly = assembly;
        const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var paths = assembly.GetType("LORModingBase.DS.PROGRAM_PATHS");
        Check(!File.Exists(Path.Combine(Path.GetDirectoryName(applicationPath), "config.json")), "The release has no legacy configuration to import");
        foreach (var entry in new[] {
            new[] { "USER_DATA_DIRECTORY", output }, new[] { "CONFIG", Path.Combine(output, "config.json") },
            new[] { "DIC_EXPORT_DATAS", Path.Combine(output, "exports") }, new[] { "DEBUG_TEST", Path.Combine(output, "debug.txt") } })
            paths.GetField(entry[0], flags).SetValue(null, entry[1]);
        Check(!File.Exists(Path.Combine(output, "config.json")), scenario + " starts with an isolated configuration");
        var configType = assembly.GetType("LORModingBase.DM.Config");
        var configField = configType.GetField("config", flags);
        if (scenario == "Existing" || scenario == "Missing")
        {
            string root = gameRoot;
            if (scenario == "Missing")
            {
                root = Path.Combine(output, "incomplete-game");
                string managed = Path.Combine(root, "LibraryOfRuina_Data", "Managed");
                Directory.CreateDirectory(managed);
                File.WriteAllText(Path.Combine(managed, "Assembly-CSharp.dll"), "");
            }
            object config = configField.GetValue(null);
            config.GetType().GetField("LORFolderPath").SetValue(config, root);
            config.GetType().GetField("isFirstLaunch").SetValue(config, false);
            configType.GetMethod("SaveData", flags).Invoke(null, null);
        }
        // 旧版会在主窗口构造期间捕获此异常并显示阻塞消息框；在首次抛出时记录失败。
        AppDomain.CurrentDomain.FirstChanceException += delegate(object sender, System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs e)
        {
            if (e.Exception is InvalidOperationException && e.Exception.Message.Contains("Owner"))
            {
                File.WriteAllText(Path.Combine(output, "failure.txt"), e.Exception.ToString());
                Console.Error.WriteLine("FAIL: " + e.Exception.Message);
                Environment.Exit(1);
            }
        };
        var app = (Application)Activator.CreateInstance(assembly.GetType("LORModingBase.App"));
        app.GetType().GetMethod("InitializeComponent").Invoke(app, null);
        // 保留真实StartupUri和默认关闭模式，覆盖主窗口与向导的完整启动顺序。
        EventManager.RegisterClassHandler(typeof(Window), Window.LoadedEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e)
        {
            var window = (Window)sender;
            window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -10000;
            window.Top = -10000;
        }));
        bool handled = false;
        bool finished = false;
        Exception failure = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += delegate
        {
            try
            {
                var wizard = app.Windows.OfType<Window>().FirstOrDefault(w => w.GetType().Name == "WelcomeWizard" && w.IsVisible);
                if (wizard != null && !handled)
                {
                    handled = true;
                    Check(scenario != "Existing", "Setup opens only when initialization is required");
                    Check(app.MainWindow != null && app.MainWindow.IsLoaded && new WindowInteropHelper(app.MainWindow).Handle != IntPtr.Zero,
                        "The main window has a native handle before setup opens");
                    Check(wizard.Owner == app.MainWindow, "The setup dialog is owned by the displayed main window");
                    var next = (Button)wizard.FindName("BtnNext");
                    Check(next.IsEnabled == (scenario != "Missing"), "Dependency checks control whether setup can continue");
                    Capture(wizard, Path.Combine(output, "setup.png"));
                    if (scenario == "Cancel" || scenario == "Missing") wizard.Close();
                    else for (int step = 0; step < 5; step++) next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return;
                }
                if (wizard != null || app.MainWindow == null || !app.MainWindow.IsLoaded) return;
                if (scenario == "Fresh" || scenario == "Existing")
                {
                    Check(scenario == "Existing" || handled, scenario == "Existing"
                        ? "A ready existing configuration skips setup" : "First launch completes setup before entering the editor");
                    Check(!(bool)configField.GetValue(null).GetType().GetField("isFirstLaunch").GetValue(configField.GetValue(null)),
                        "Successful setup persists the completed state");
                    var data = (IDictionary)assembly.GetType("LORModingBase.DM.GameInfos").GetField("staticInfos", flags).GetValue(null);
                    Check(data.Count >= 8, "The editor loads game data after startup");
                    Capture(app.MainWindow, Path.Combine(output, "main.png"));
                    finished = true;
                    app.Shutdown();
                }
            }
            catch (Exception ex) { failure = ex; app.Shutdown(1); }
        };
        using (var timeout = new System.Threading.Timer(delegate
        {
            File.WriteAllText(Path.Combine(output, "failure.txt"), "Startup did not complete within 45 seconds.");
            Environment.Exit(2);
        }, null, 45000, System.Threading.Timeout.Infinite))
        {
            timer.Start();
            app.Run();
            timer.Stop();
        }
        if (failure != null) throw failure;
        if (scenario == "Cancel" || scenario == "Missing")
        {
            Check(handled && !app.Windows.OfType<Window>().Any(w => w.IsVisible), "Closing setup exits without leaving a partial editor");
            if (scenario == "Cancel")
                Check((bool)configField.GetValue(null).GetType().GetField("isFirstLaunch").GetValue(configField.GetValue(null)),
                    "Cancelling first launch does not mark setup complete");
        }
        else Check(finished, "Startup reaches a usable main editor window");
        Console.WriteLine("PASS COUNT: " + passed + " (" + scenario + ")");
    }
}
