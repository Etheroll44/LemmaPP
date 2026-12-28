using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LemmaPlusPlus.Desktop.Views;

namespace LemmaPlusPlus.Desktop;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = SettingsStore.ForCurrentUser();
            var files = new SketchLibrary(settings.DirectoryPath);
            desktop.MainWindow = new MainWindow(settings, files, startFile: desktop.Args?.FirstOrDefault(
                arg => arg.EndsWith(".lemma", StringComparison.OrdinalIgnoreCase)));
        }

        base.OnFrameworkInitializationCompleted();
    }
}
