using System;
using System.Globalization;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Accounts;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Verification;
using ReversiGameSystem.Views;
using ReversiGameSystem.Views.Controls;
using AccountClientStub = ReversiGameSystem.Client.Tests.TestDoubles.AccountClientStub;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class EmailDeliveryDialogTests
{
    private const string EmailCorrelationId = "5fa47762-e210-4694-8d46-342237364209";
    private const string VerificationCode = "123456";
    private static readonly DateTime Expiration = new DateTime(
        2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void EmailDelivery_FirstQueryPending_ShowsCheckingMessage()
    {
        void VerifyInitialMessage()
        {
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(LocalizationManager.Instance[
                    "EmailVerification_CheckingMessage"], ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }

            async Task<EmailDeliveryStatus> ReadStatus(
                string correlationId, CancellationToken token)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return EmailDeliveryStatus.Unknown;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyInitialMessage);
    }

    [TestMethod]
    [DataRow("Sent", "EmailVerification_SentMessage")]
    [DataRow("Failed", "EmailVerification_FailedMessage")]
    [DataRow("Unknown", "EmailVerification_UnknownMessage")]
    public void EmailDelivery_TerminalStatus_ShowsSpecificMessage(string statusName, string key)
    {
        void VerifyMessage()
        {
            EmailDeliveryStatus status = (EmailDeliveryStatus)Enum.Parse(
                typeof(EmailDeliveryStatus), statusName);
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = (_, _) => Task.FromResult(status);
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(FormatExpectedMessage(key),
                    ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyMessage);
    }

    [TestMethod]
    [DataRow(true, "EmailVerification_TrackingConnectionMessage")]
    [DataRow(false, "EmailVerification_TrackingUnavailableMessage")]
    public void EmailDelivery_QueryFails_ExplainsTheFailure(bool connectionFailure, string key)
    {
        void VerifyFailure()
        {
            Exception failure = connectionFailure ? new TimeoutException()
                : new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = (_, _) =>
                Task.FromException<EmailDeliveryStatus>(failure);
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(LocalizationManager.Instance[key], ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyFailure);
    }

    [TestMethod]
    public void EmailDelivery_ReusedCode_ShowsOriginalEmailInformation()
    {
        void VerifyReuseNotice()
        {
            TextInputDialogOptions options = CreateOptions();
            options.ReadIssuedCode = () => new IssuedVerificationCode(
                Expiration, true, EmailCorrelationId);
            options.ReadEmailDeliveryStatus = (_, _) => Task.FromResult(EmailDeliveryStatus.Sent);
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(FormatExpectedMessage("EmailVerification_ReusedSentMessage"),
                    ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyReuseNotice);
    }

    [TestMethod]
    public void EmailDelivery_ReusedWithoutReference_DoesNotQueryDelivery()
    {
        void VerifyReuse()
        {
            int queries = 0;
            TextInputDialogOptions options = CreateOptions();
            options.ReadIssuedCode = () => new IssuedVerificationCode(Expiration, true, null);
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(0, queries);
            }
            finally
            {
                dialog.Close();
            }
            Task<EmailDeliveryStatus> ReadStatus(string correlationId, CancellationToken token)
            {
                queries++;
                return Task.FromResult(EmailDeliveryStatus.Sent);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyReuse);
    }

    [TestMethod]
    public void EmailDelivery_Pending_DoesNotBlockCodeConfirmation()
    {
        void VerifyConfirmation()
        {
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = (_, _) =>
                Task.FromResult(EmailDeliveryStatus.Pending);
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();
                ((CodeInput)dialog.FindName("codeInput")).ReplaceCode(VerificationCode);

                Assert.IsTrue(((Button)dialog.FindName("confirmButton")).IsEnabled);
            }
            finally
            {
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyConfirmation);
    }

    [TestMethod]
    public void EmailDelivery_PendingThenSent_UpdatesMessage()
    {
        void VerifyDelivery()
        {
            int queries = 0;
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();
                MatchScreenTests.PumpUntil(() => queries == 2);

                Assert.AreEqual(FormatExpectedMessage("EmailVerification_SentMessage"),
                    ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
            Task<EmailDeliveryStatus> ReadStatus(string correlationId, CancellationToken token)
            {
                queries++;
                return Task.FromResult(queries == 1
                    ? EmailDeliveryStatus.Pending : EmailDeliveryStatus.Sent);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDelivery);
    }

    [TestMethod]
    public void EmailDelivery_ClosedDialog_CancelsPendingQuery()
    {
        void VerifyCancellation()
        {
            CancellationToken observed = default;
            TextInputDialogOptions options = CreateOptions();
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            dialog.Show();

            dialog.Close();

            Assert.IsTrue(observed.IsCancellationRequested);

            async Task<EmailDeliveryStatus> ReadStatus(
                string correlationId, CancellationToken token)
            {
                observed = token;
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return EmailDeliveryStatus.Unknown;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCancellation);
    }

    [TestMethod]
    public async Task PasswordRecovery_CodeRequested_DoesNotQueryEmailDelivery()
    {
        AccountClientStub client = new AccountClientStub();
        AccountViewModel model = new AccountViewModel(client, new ClientSession());

        await model.RequestPasswordResetCode("player@example.test");

        Assert.AreEqual(0, client.DeliveryQueries);
    }

    [TestMethod]
    public void EmailDelivery_CompletedResult_ReopenedDialogDoesNotQueryAgain()
    {
        void VerifyCompletedResult()
        {
            int queries = 0;
            TextInputDialogOptions options = CreateOptions();
            options.LastEmailDeliveryStatus = EmailDeliveryStatus.Failed;
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(0, queries);
            }
            finally
            {
                dialog.Close();
            }
            Task<EmailDeliveryStatus> ReadStatus(string correlationId, CancellationToken token)
            {
                queries++;
                return Task.FromResult(EmailDeliveryStatus.Sent);
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyCompletedResult);
    }

    [TestMethod]
    public void EmailDelivery_CheckWindowEnds_CancelsQueryWithoutReportingDeliveryFailure()
    {
        void VerifyDeadline()
        {
            const int CheckWindowSeconds = 1;
            CancellationToken observed = default;
            TextInputDialogOptions options = CreateOptions();
            options.EmailDeliveryCheckUntilUtc = DateTime.UtcNow.AddSeconds(CheckWindowSeconds);
            options.ReadEmailDeliveryStatus = ReadStatus;
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();
                MatchScreenTests.PumpUntil(() => observed.IsCancellationRequested);

                Assert.AreEqual(FormatExpectedMessage("EmailVerification_TrackingTimeoutMessage"),
                    ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
            async Task<EmailDeliveryStatus> ReadStatus(
                string correlationId, CancellationToken token)
            {
                observed = token;
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return EmailDeliveryStatus.Unknown;
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyDeadline);
    }

    [TestMethod]
    public void EmailDelivery_ExpiredCheckWindow_ShowsTimeoutMessage()
    {
        void VerifyExpiredWindow()
        {
            TextInputDialogOptions options = CreateOptions();
            options.EmailDeliveryCheckUntilUtc = DateTime.UtcNow.AddMinutes(-1);
            options.ReadEmailDeliveryStatus = (_, _) => Task.FromResult(EmailDeliveryStatus.Sent);
            TextInputDialogWindow dialog = new TextInputDialogWindow(options,
                LocalizationManager.Instance);
            try
            {
                dialog.Show();

                Assert.AreEqual(FormatExpectedMessage("EmailVerification_TrackingTimeoutMessage"),
                    ReadMessage(dialog));
            }
            finally
            {
                dialog.Close();
            }
        }
        WpfTestApplication.Current.VerifyScreen(VerifyExpiredWindow);
    }

    private static TextInputDialogOptions CreateOptions()
    {
        return new TextInputDialogOptions("LoginScreen_VerificationCodeDialogTitle",
            "LoginScreen_VerificationCodeDialogMessage", "LoginScreen_VerificationCodeDialogLabel")
        {
            RequireText = true,
            CodeKind = CodeKind.Verification,
            ReadIssuedCode = () => new IssuedVerificationCode(Expiration, false, EmailCorrelationId)
        };
    }

    private static string FormatExpectedMessage(string key)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(LocalizationManager.Instance.CultureName);
        string expiration = LocalDateTimeFormatter.Format(Expiration, culture);
        return string.Format(LocalizationManager.Instance[key], expiration);
    }

    private static string ReadMessage(TextInputDialogWindow dialog)
    {
        return ((TextBlock)dialog.FindName("dialogMessageTextBlock")).Text;
    }
}
