using System;
using System.Runtime.Serialization;
using System.ServiceModel;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Authentication;
using ReversiGameSystem.Features.Authentication;
using ReversiGameSystem.Localization;
using ReversiGameSystem.Services;
using ReversiGameSystem.Verification;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SessionViewModelTests
{
    private const int CodeLifetimeMinutes = 5;
    private const string LoginIdentifier = "Player";
    private const string AcceptedCode = "123456";
    private const string RejectedCode = "000000";
    private const string ConfirmedToken = "confirmed-session";
    private string _originalCulture = string.Empty;

    [TestInitialize]
    public void RememberCulture()
    {
        _originalCulture = LocalizationManager.Instance.CultureName;
    }

    [TestCleanup]
    public void RestoreCulture()
    {
        LocalizationManager.Instance.CultureName = _originalCulture;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CompleteLogin_SavedLanguageFails_PreservesIdentityAndCurrentLanguage(
        bool missingResources)
    {
        LocalizationManager.Instance.TrySetCulture("en-US");
        using SessionHost host = new SessionHost
        {
            PreferredLocaleCode = missingResources ? "es-MX" : "fr-FR"
        };
        ClientSession current = new ClientSession();
        LocalizationManager localization = missingResources
            ? new LocalizationManager(new LanguageChangeServiceTests.LanguageResourceManagerStub(
                "MissingResources")) : LocalizationManager.Instance;
        SessionViewModel model = new SessionViewModel(host.Client, current, localization);

        await model.CompleteLogin(LoginIdentifier, AcceptedCode);

        Assert.AreEqual((Token: ConfirmedToken, Culture: "en-US"),
            (Token: current.SessionToken, Culture: localization.CultureName));
    }

    [TestMethod]
    public async Task CompleteLogin_UnavailableLanguage_PreservesSavedPreference()
    {
        const string SavedCulture = "fr-FR";
        using SessionHost host = new SessionHost { PreferredLocaleCode = SavedCulture };
        SessionViewModel model = new SessionViewModel(host.Client, new ClientSession());

        await model.CompleteLogin(LoginIdentifier, AcceptedCode);

        Assert.AreEqual(SavedCulture, host.Client.ReadAuthenticatedSession().PreferredLocaleCode);
    }

    [TestMethod]
    public async Task CompleteLogin_ConfirmedSession_AppliesIdentityAndSavedLanguage()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        SessionStatus status = await model.CompleteLogin(LoginIdentifier, AcceptedCode);

        Assert.AreEqual(SessionStatus.Success, status);
        Assert.AreEqual(ConfirmedToken, current.SessionToken);
        Assert.AreEqual(LoginIdentifier, current.Username);
        Assert.AreEqual("es-MX", LocalizationManager.Instance.CultureName);
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    public async Task CompleteLogin_InvalidCodeFormat_DoesNotCallServer()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        SessionStatus status = await model.CompleteLogin(LoginIdentifier, "invalid");

        Assert.AreEqual(SessionStatus.InvalidVerificationCode, status);
        Assert.AreEqual(0, host.LoginCalls);
        Assert.IsNull(current.SessionToken);
    }

    [TestMethod]
    public async Task CompleteLogin_ServerRejectsCode_DoesNotApplyIdentity()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        SessionStatus status = await model.CompleteLogin(LoginIdentifier, RejectedCode);

        Assert.AreEqual(SessionStatus.InvalidVerificationCode, status);
        Assert.IsNull(current.SessionToken);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CompleteLogin_PageClosedBeforeReply_DiscardsLateSession(bool reopenPage)
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);
        host.BeforeLoginReply = ClosePage;

        SessionStatus status = await model.CompleteLogin(LoginIdentifier, AcceptedCode);

        Assert.AreEqual(SessionStatus.InvalidSession, status);
        Assert.IsNull(current.SessionToken);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
        Assert.IsFalse(model.IsSubmitting);

        void ClosePage()
        {
            model.StopSessionOperations();
            if (reopenPage)
            {
                model.StartSessionOperations();
            }
        }
    }

    [TestMethod]
    public async Task CompleteLogin_ServiceFault_PropagatesAndRestoresControls()
    {
        using SessionHost host = new SessionHost();
        host.FailLogin = true;
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        await Assert.ThrowsExactlyAsync<FaultException<Proxy.ServiceFault>>(
            () => model.CompleteLogin(LoginIdentifier, AcceptedCode));

        Assert.IsNull(current.SessionToken);
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    public async Task CompleteLogin_MalformedServerReply_PropagatesTechnicalFailure()
    {
        using SessionHost host = new SessionHost();
        host.MalformedLogin = true;
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        await Assert.ThrowsExactlyAsync<SerializationException>(
            () => model.CompleteLogin(LoginIdentifier, AcceptedCode));

        Assert.IsNull(current.SessionToken);
        Assert.IsFalse(model.IsSubmitting);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
    }

    [TestMethod]
    public async Task RequestLoginCode_MissingPassword_DoesNotCallServer()
    {
        using SessionHost host = new SessionHost();
        SessionViewModel model = new SessionViewModel(host.Client, new ClientSession());

        SessionStatus status = await model.RequestLoginCode(LoginIdentifier, string.Empty);

        Assert.AreEqual(SessionStatus.MissingCredentials, status);
        Assert.AreEqual(0, host.CodeRequests);
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    [DataRow(false, "5fa47762-e210-4694-8d46-342237364209")]
    [DataRow(true, "5fa47762-e210-4694-8d46-342237364209")]
    [DataRow(true, null)]
    public async Task RequestLoginCode_IssuedCode_PreservesOriginalDeliveryReference(
        bool reused, string? correlationId)
    {
        using SessionHost host = new SessionHost();
        host.IssuedCode.IsReused = reused;
        host.IssuedCode.EmailCorrelationId = correlationId;
        SessionViewModel model = new SessionViewModel(host.Client, new ClientSession());

        await model.RequestLoginCode(LoginIdentifier, "Password1!");
        IssuedVerificationCode actual = model.IssuedCode!;

        (DateTime ExpiresAtUtc, bool IsReused, string? EmailCorrelationId) expected =
            (host.IssuedCode.ExpiresAtUtc, reused, correlationId);
        Assert.AreEqual(expected,
            (actual.ExpiresAtUtc, actual.IsReused, actual.EmailCorrelationId));
    }

    [TestMethod]
    public async Task OpenGuestSession_ConfirmedReply_AppliesGuestIdentity()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);

        SessionStatus status = await model.OpenGuestSession("Visitor");

        Assert.AreEqual(SessionStatus.Success, status);
        Assert.AreEqual("Guest-Visitor", current.GuestName);
        Assert.IsTrue(current.IsGuest);
        Assert.IsNull(current.AccountId);
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    public async Task CloseCurrentSession_ConfirmedReply_ClearsIdentityAndSnapshot()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);
        await model.CompleteLogin(LoginIdentifier, AcceptedCode);

        SessionStatus status = await model.CloseCurrentSession();

        Assert.AreEqual(SessionStatus.Success, status);
        Assert.IsNull(current.SessionToken);
        Assert.IsNull(current.AccountId);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
    }

    [TestMethod]
    public async Task CloseCurrentSession_UnavailableServer_KeepsConfirmedIdentity()
    {
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);
        await model.CompleteLogin(LoginIdentifier, AcceptedCode);
        host.Unavailable = true;

        SessionStatus status = await model.CloseCurrentSession();

        Assert.AreEqual(SessionStatus.ServiceUnavailable, status);
        Assert.AreEqual(ConfirmedToken, current.SessionToken);
        Assert.AreEqual(ConfirmedToken, host.Client.ReadAuthenticatedSession().SessionToken);
        Assert.IsFalse(model.IsSubmitting);
    }

    [TestMethod]
    public async Task CloseCurrentSession_AnotherSessionOpened_DoesNotClearNewIdentity()
    {
        const string NewToken = "newer-session";
        using SessionHost host = new SessionHost();
        ClientSession current = new ClientSession();
        SessionViewModel model = new SessionViewModel(host.Client, current);
        await model.CompleteLogin(LoginIdentifier, AcceptedCode);
        host.BeforeCloseReply = OpenNewSession;

        SessionStatus status = await model.CloseCurrentSession();

        Assert.AreEqual(SessionStatus.InvalidSession, status);
        Assert.AreEqual(NewToken, current.SessionToken);
        Assert.IsTrue(current.IsGuest);

        void OpenNewSession()
        {
            current.StartGuest(new GuestAccountSession(NewToken, "Guest-New",
                DateTime.UtcNow.AddHours(1)));
        }
    }

    [TestMethod]
    public async Task CompleteLogin_FailedSecondAttempt_DoesNotExposePreviousSnapshot()
    {
        using SessionHost host = new SessionHost();
        await host.Client.CompleteLogin(LoginIdentifier, AcceptedCode);

        SessionStatus status = await host.Client.CompleteLogin(LoginIdentifier, RejectedCode);

        Assert.AreEqual(SessionStatus.InvalidVerificationCode, status);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Login_ServerRateLimit_ReturnsExpectedStatusWithoutIdentity(bool requestCode)
    {
        using SessionHost host = new SessionHost { RateLimited = true };
        SessionStatus status = requestCode
            ? await host.Client.RequestLoginCode(LoginIdentifier, "Password1!")
            : await host.Client.CompleteLogin(LoginIdentifier, AcceptedCode);

        Assert.AreEqual(SessionStatus.RateLimitExceeded, status);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => host.Client.ReadAuthenticatedSession());
    }

    [ServiceContract(Name = "ISessionService", Namespace = "urn:reversi:services:v1")]
    public interface ISessionTestService
    {
        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = "urn:reversi:contracts:v1")]
        public Proxy.IssuedVerificationCode RequestLoginCode(
            string loginIdentifier, string password);
        [OperationContract]
        [FaultContract(typeof(Proxy.SessionFault), Namespace = "urn:reversi:contracts:v1")]
        [FaultContract(typeof(Proxy.ServiceFault), Namespace = "urn:reversi:diagnostics:v1")]
        public Proxy.AuthenticatedSession CompleteLogin(string loginIdentifier,
            string verificationCode);
        [OperationContract]
        public Proxy.GuestSession OpenGuestSession(string displayName);
        [OperationContract]
        public void CloseSession(string sessionToken);
    }

    [ServiceBehavior(InstanceContextMode = InstanceContextMode.Single,
        ConcurrencyMode = ConcurrencyMode.Multiple, UseSynchronizationContext = false)]
    private sealed class SessionHost : ISessionTestService, IDisposable
    {
        private readonly ServiceHost _host;
        private readonly EndpointAddress _endpoint;
        internal SessionClient Client { get; }
        internal int LoginCalls { get; private set; }
        internal int CodeRequests { get; private set; }
        internal Action? BeforeLoginReply { get; set; }
        internal Action? BeforeCloseReply { get; set; }
        internal bool RateLimited { get; set; }
        internal bool FailLogin { get; set; }
        internal string PreferredLocaleCode { get; set; } = "es-MX";
        internal bool MalformedLogin { get; set; }
        internal bool Unavailable { get; set; }
        internal Proxy.IssuedVerificationCode IssuedCode { get; } =
            new Proxy.IssuedVerificationCode
            {
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(CodeLifetimeMinutes)
            };

        internal SessionHost()
        {
            string address = "net.pipe://localhost/SessionMigration_"
                + Guid.NewGuid().ToString("N");
            _endpoint = new EndpointAddress(address);
            _host = new ServiceHost(this);
            _host.AddServiceEndpoint(typeof(ISessionTestService),
                InMemoryClientWcfHost.CreateBinding(), address);
            _host.Open();
            Client = new SessionClient(NullLogger<SessionClient>.Instance, CreateClient);
        }

        private Proxy.SessionServiceClient CreateClient()
        {
            EndpointAddress endpoint = Unavailable
                ? new EndpointAddress(_endpoint.Uri.AbsoluteUri + "/unavailable") : _endpoint;
            return new Proxy.SessionServiceClient(InMemoryClientWcfHost.CreateBinding(), endpoint);
        }

        public Proxy.IssuedVerificationCode RequestLoginCode(
            string loginIdentifier, string password)
        {
            CodeRequests++;
            RejectRateLimitedLogin();
            return IssuedCode;
        }

        public Proxy.AuthenticatedSession CompleteLogin(string loginIdentifier,
            string verificationCode)
        {
            LoginCalls++;
            RejectRateLimitedLogin();
            if (FailLogin)
            {
                throw new FaultException<Proxy.ServiceFault>(new Proxy.ServiceFault());
            }
            if (verificationCode != AcceptedCode)
            {
                throw new FaultException<Proxy.SessionFault>(new Proxy.SessionFault
                {
                    Reason = Proxy.SessionFailure.InvalidVerificationCode
                });
            }
            BeforeLoginReply?.Invoke();
            return new Proxy.AuthenticatedSession
            {
                SessionToken = MalformedLogin ? string.Empty : ConfirmedToken,
                Account = new Proxy.AccountReference { AccountId = 7, Username = LoginIdentifier },
                EmailAddress = "player@example.test",
                PreferredLocaleCode = PreferredLocaleCode,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
            };
        }

        private void RejectRateLimitedLogin()
        {
            if (RateLimited)
            {
                throw new FaultException<Proxy.SessionFault>(new Proxy.SessionFault
                {
                    Reason = Proxy.SessionFailure.RateLimitExceeded
                });
            }
        }

        public Proxy.GuestSession OpenGuestSession(string displayName)
        {
            return new Proxy.GuestSession
            {
                SessionToken = "guest-token",
                DisplayName = "Guest-" + displayName,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
            };
        }

        public void CloseSession(string sessionToken)
        {
            BeforeCloseReply?.Invoke();
        }

        public void Dispose()
        {
            Client.DiscardSession();
            _host.Abort();
        }
    }
}
