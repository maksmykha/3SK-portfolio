using Avalonia;
using Avalonia.Headless;
using _3SK;

[assembly: AvaloniaTestApplication(typeof(_3SK.Tests.TestAppBuilder))]

namespace _3SK.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

internal static class AvaloniaTestSession
{
    public static Task Dispatch(Action action) =>
        HeadlessUnitTestSession
            .GetOrStartForAssembly(typeof(TestAppBuilder).Assembly)
            .Dispatch(action, CancellationToken.None);
}
