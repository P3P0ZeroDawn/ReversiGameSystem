using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Host;
using ReversiGameSystem.Server.ServiceApi;

namespace ReversiGameSystem.Server.Tests.UnitTests.Host;

[TestClass]
[TestCategory("Unit")]
public sealed class DiagnosticExitCodeTests
{
    private const string OutputDisposedKey = "OutputDisposed";
    private const string ServerExitCodeKey = "ServerExitCode";
    private const string ActualExitCodeKey = "ActualExitCode";
    private const string DiagnosticFailureKey = "HasDiagnosticFailures";

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WriteLoggerFallback_OutputFailure_MarksDiagnosticIncident(bool outputDisposed)
    {
        void VerifyFailure(AppDomain domain)
        {
            domain.SetData(OutputDisposedKey, outputDisposed);
            domain.DoCallBack(WriteFailedFallback);

            Assert.IsTrue((bool)domain.GetData(DiagnosticFailureKey));
        }
        VerifyIsolatedDiagnostics(VerifyFailure);
    }

    [TestMethod]
    public void WriteLoggerFallback_SuccessfulOutput_DoesNotMarkDiagnosticIncident()
    {
        void VerifySuccessfulOutput(AppDomain domain)
        {
            domain.DoCallBack(WriteSuccessfulFallback);

            Assert.IsFalse((bool)domain.GetData(DiagnosticFailureKey));
        }
        VerifyIsolatedDiagnostics(VerifySuccessfulOutput);
    }

    [TestMethod]
    public void WriteLoggerFallback_OutputRecovered_PreservesEarlierIncident()
    {
        void VerifyEarlierIncident(AppDomain domain)
        {
            domain.DoCallBack(WriteFailedFallback);

            domain.DoCallBack(WriteSuccessfulFallback);

            Assert.IsTrue((bool)domain.GetData(DiagnosticFailureKey));
        }
        VerifyIsolatedDiagnostics(VerifyEarlierIncident);
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    public void DetermineExitCode_NoDiagnosticIncident_PreservesServerExitCode(
        int serverExitCode, int expectedExitCode)
    {
        void VerifyNormalExit(AppDomain domain)
        {
            domain.SetData(ServerExitCodeKey, serverExitCode);
            domain.DoCallBack(ReadExitCode);
            int actualExitCode = (int)domain.GetData(ActualExitCodeKey);

            Assert.AreEqual(expectedExitCode, actualExitCode);
        }
        VerifyIsolatedDiagnostics(VerifyNormalExit);
    }

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    public void DetermineExitCode_DiagnosticIncident_ReturnsFailureWithoutReplacingExistingFailure(
        int serverExitCode, int expectedExitCode)
    {
        void VerifyIncidentExit(AppDomain domain)
        {
            domain.DoCallBack(WriteFailedFallback);

            domain.SetData(ServerExitCodeKey, serverExitCode);
            domain.DoCallBack(ReadExitCode);
            int actualExitCode = (int)domain.GetData(ActualExitCodeKey);

            Assert.AreEqual(expectedExitCode, actualExitCode);
        }
        VerifyIsolatedDiagnostics(VerifyIncidentExit);
    }

    private static void VerifyIsolatedDiagnostics(Action<AppDomain> verification)
    {
        AppDomainSetup setup = new AppDomainSetup
        {
            ApplicationBase = AppDomain.CurrentDomain.BaseDirectory,
            ConfigurationFile = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile
        };
        AppDomain domain = AppDomain.CreateDomain(
            nameof(DiagnosticExitCodeTests) + Guid.NewGuid().ToString("N"), null, setup);
        try
        {
            domain.SetData(OutputDisposedKey, false);
            verification(domain);
        }
        finally
        {
            AppDomain.Unload(domain);
        }
    }
    private static void WriteFailedFallback()
    {
        bool outputDisposed = (bool)AppDomain.CurrentDomain.GetData(OutputDisposedKey);
        using FailingDiagnosticWriter output = new FailingDiagnosticWriter(outputDisposed);
        WriteFallback(output);
    }

    private static void WriteSuccessfulFallback()
    {
        using StringWriter output = new StringWriter();
        WriteFallback(output);
    }

    private static void ReadExitCode()
    {
        AppDomain domain = AppDomain.CurrentDomain;
        int serverExitCode = (int)domain.GetData(ServerExitCodeKey);
        domain.SetData(ActualExitCodeKey, Program.DetermineExitCode(serverExitCode));
    }

    private static void WriteFallback(TextWriter output)
    {
        TextWriter previousError = Console.Error;
        try
        {
            Console.SetError(output);
            FailureDiagnostics.WriteLoggerFallback("Diagnostic fallback test.",
                new InvalidOperationException("private-operation-detail"),
                new IOException("private-logger-detail"));
        }
        finally
        {
            Console.SetError(previousError);
        }
        AppDomain.CurrentDomain.SetData(
            DiagnosticFailureKey, FailureDiagnostics.HasDiagnosticFailures);
    }

    private sealed class FailingDiagnosticWriter : TextWriter
    {
        private readonly bool _outputDisposed;

        internal FailingDiagnosticWriter(bool outputDisposed)
        {
            _outputDisposed = outputDisposed;
        }

        public override Encoding Encoding
        {
            get
            {
                return Encoding.UTF8;
            }
        }

        public override void WriteLine(string? value)
        {
            if (_outputDisposed)
            {
                throw new ObjectDisposedException(nameof(FailingDiagnosticWriter));
            }
            throw new IOException("The diagnostic output is unavailable.");
        }
    }

}
