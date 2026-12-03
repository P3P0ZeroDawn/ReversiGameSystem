using Microsoft.VisualStudio.TestTools.UnitTesting;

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
