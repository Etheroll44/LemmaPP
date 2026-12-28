using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(LemmaPlusPlus.Desktop.Tests.TestApp))]

namespace LemmaPlusPlus.Desktop.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .WithInterFont()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
