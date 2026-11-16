using Avalonia;
using Avalonia.Headless;
using _3SK;

[assembly: AvaloniaTestApplication(typeof(TESTS._3SK.TestAppBuilder))]

namespace TESTS._3SK;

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
