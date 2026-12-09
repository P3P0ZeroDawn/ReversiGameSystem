using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Domain.Accounts;
using ReversiGameSystem.Server.Persistence.Players;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

[TestClass]
[TestCategory("Integration")]
public sealed class PlayerImageAssociationIntegrationTests
{
    private const string ImagePrefix = "test-images/";
    private string _root = string.Empty;
    private SessionStore _sessions = null!;
    private AuthenticatedSession _session = null!;
    private PlayerImageRepository _images = null!;
    private ProfileImageData _image = null!;
    private string _previousReference = string.Empty;
    private Func<string> _readStoredReference = null!;

    [TestInitialize]
    public void InitializeImageStorage()
    {
        _root = Path.Combine(Path.GetTempPath(), "ReversiGameSystem.Tests",
            Guid.NewGuid().ToString("N"));
        _sessions = new SessionStore(new UtcClockStub(), NullLogger<SessionStore>.Instance);
        _session = TestSessionHelper.CreateSession(_sessions, 17, "ImageOwner", "es-MX");
        _images = new PlayerImageRepository(_root, ImagePrefix);
        using Bitmap source = new Bitmap(1, 1);
        using MemoryStream encoded = new MemoryStream();
        source.Save(encoded, ImageFormat.Png);
        _image = new ProfileImageData(encoded.ToArray(), "image/png");
        _previousReference = _images.SaveImage(_image, PlayerImageKind.Profile).Value
            ?? throw new InvalidOperationException("The previous image was not stored.");
    }

    [TestCleanup]
    public void DeleteImageStorage()
    {
        Directory.Delete(_root, true);
    }

    [TestMethod]
    [DataRow(PlayerImageKind.Profile, false)]
    [DataRow(PlayerImageKind.Profile, true)]
    [DataRow(PlayerImageKind.BoardBackground, false)]
    [DataRow(PlayerImageKind.BoardBackground, true)]
    public void ChangeImage_UnconfirmedAssociation_KeepsBothFiles(
        PlayerImageKind kind, bool transactionCommitted)
    {
        Action update = ConfigureAssociationFailure(kind, transactionCommitted);

        Assert.Throws<InvalidOperationException>(update);
        int actualFileCount = Directory.GetFiles(_root).Length;

        Assert.AreEqual(2, actualFileCount);
    }

    [TestMethod]
    [DataRow(PlayerImageKind.Profile, false)]
    [DataRow(PlayerImageKind.Profile, true)]
    [DataRow(PlayerImageKind.BoardBackground, false)]
    [DataRow(PlayerImageKind.BoardBackground, true)]
    public void ChangeImage_UnconfirmedAssociation_StoredReferenceHasExistingFile(
        PlayerImageKind kind, bool transactionCommitted)
    {
        Action update = ConfigureAssociationFailure(kind, transactionCommitted);

        Assert.Throws<InvalidOperationException>(update);
        string storedReference = _readStoredReference();
        bool actualExists = File.Exists(Path.Combine(_root, Path.GetFileName(storedReference)));

        Assert.IsTrue(actualExists);
    }

    private Action ConfigureAssociationFailure(PlayerImageKind kind, bool transactionCommitted)
    {
        InvalidOperationException failure = new InvalidOperationException(
            "The database association could not be confirmed.");
        Action update;
        if (kind == PlayerImageKind.Profile)
        {
            PlayerProfileRepositoryStub profiles = new PlayerProfileRepositoryStub
            {
                ImageReferenceResult = new ProfileResult<string>(_previousReference),
                SetProfileImageFailure = failure,
                CommitBeforeAssociationFailure = transactionCommitted
            };
            PlayerProfileApplicationService service = new PlayerProfileApplicationService(
                _sessions, profiles, _images, NullLogger<PlayerProfileApplicationService>.Instance);
            _readStoredReference = () => profiles.ImageReferenceResult.Value
                ?? throw new InvalidOperationException("The profile reference is unavailable.");
            update = () => service.UpdateImage(_session.SessionToken, _image);
        }
        else
        {
            PreferencesRepositoryStub preferences = new PreferencesRepositoryStub
            {
                AssociationFailure = failure,
                CommitBeforeAssociationFailure = transactionCommitted
            };
            preferences.StoredPreferences.BoardBackgroundReference = _previousReference;
            PreferencesApplicationService service = new PreferencesApplicationService(
                _sessions, preferences, _images,
                NullLogger<PreferencesApplicationService>.Instance);
            _readStoredReference = () => preferences.StoredPreferences.BoardBackgroundReference;
            update = () => service.ChangeBoardBackground(_session.SessionToken, _image);
        }
        return update;
    }
}
