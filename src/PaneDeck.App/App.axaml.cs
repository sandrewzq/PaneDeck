using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PaneDeck.App.Services;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace PaneDeck.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var windows = Program.Services.GetRequiredService<WindowManager>();
            windows.Start(desktop);
            Log.Information("PaneDeck 启动，恢复 {WindowCount} 个窗口", windows.Windows.Count);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
