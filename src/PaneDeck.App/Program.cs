using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using PaneDeck.App.Services;
using PaneDeck.App.ViewModels;
using PaneDeck.Core;
using PaneDeck.Core.Operations;
using PaneDeck.Core.Settings;
using PaneDeck.Native;
using Serilog;

namespace PaneDeck.App;

internal static class Program
{
    internal static IServiceProvider Services { get; private set; } = null!;

    [STAThread]
    public static void Main(string[] args)
    {
        AppPaths.EnsureCreated();
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(AppPaths.LogsDirectory, "panedeck-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();

        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            Log.Fatal(eventArgs.ExceptionObject as Exception, "AppDomain 未处理异常");
        TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
        {
            Log.Error(eventArgs.Exception, "未观察的任务异常");
            eventArgs.SetObserved();
        };

        var services = new ServiceCollection();
        services.AddSingleton(new JsonSettingsStore(AppPaths.SettingsFile));
        services.AddSingleton(new JsonSessionStore(AppPaths.SessionFile));
        services.AddSingleton<NativePlugin>();
        services.AddSingleton<IIconProvider, NativeIconProvider>();
        services.AddSingleton<ITrashService, NativeTrashService>();
        services.AddSingleton<FileOperationService>();
        services.AddSingleton<FileClipboard>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddTransient<MainWindowViewModel>();
        services.AddSingleton<WindowManager>();
        Services = services.BuildServiceProvider();

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "未处理的异常");
            throw;
        }
        finally
        {
            Log.CloseAndFlush();
            (Services as IDisposable)?.Dispose();
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
