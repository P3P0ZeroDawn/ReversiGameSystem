using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public static class TestAssemblyLifecycle
{
    [AssemblyCleanup]
    public static void CloseWpfApplication()
    {
        WpfTestApplication.CloseSharedApplication();
    }
}
