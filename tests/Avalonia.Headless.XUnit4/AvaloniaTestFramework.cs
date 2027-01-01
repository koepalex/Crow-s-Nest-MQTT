using System.Reflection;
using Xunit.v3;

namespace Avalonia.Headless.XUnit;

internal sealed class AvaloniaTestFramework : XunitTestFramework
{
    private readonly string? _configFileName;

    // xunit.v3 4.x creates the framework with the config file name when there is such a constructor,
    // and with the parameterless constructor otherwise.
    public AvaloniaTestFramework()
    {
    }

    public AvaloniaTestFramework(string? configFileName)
        : base(configFileName)
        => _configFileName = configFileName;

    protected override ITestFrameworkDiscoverer CreateDiscoverer(Assembly assembly)
        => new AvaloniaTestFrameworkDiscoverer(CreateTestAssembly(assembly));

    protected override ITestFrameworkExecutor CreateExecutor(Assembly assembly)
        => new AvaloniaTestFrameworkExecutor(CreateTestAssembly(assembly));

    private XunitTestAssembly CreateTestAssembly(Assembly assembly)
#if XUNIT_V4
        => new(assembly, _configFileName, assemblyName: null, version: assembly.GetName().Version);
#else
        => new(assembly, _configFileName, assembly.GetName().Version);
#endif
}
