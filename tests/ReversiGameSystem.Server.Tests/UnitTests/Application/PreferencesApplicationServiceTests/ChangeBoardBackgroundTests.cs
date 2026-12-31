using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PreferencesApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class ChangeBoardBackgroundTests : PreferencesApplicationServiceTestBase
{
    [TestMethod]
    public void ChangeBoardBackground_MissingToken_ReturnsMissingSessionTokenWithoutSave()
    {
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.MissingSessionToken;
        const int ExpectedSaveCount = 0;
        const int ExpectedWriteCount = 0;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(string.Empty, image);
        int actualSaveCount = Images.SaveCount;
        int actualWriteCount = Repository.WriteCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedSaveCount, actualSaveCount);
        Assert.AreEqual(ExpectedWriteCount, actualWriteCount);
    }

    [TestMethod]
    public void ChangeBoardBackground_NullImage_ReturnsInvalidImageWithoutSave()
    {
        PreferencesStatus expectedStatus = PreferencesStatus.InvalidImage;
        const int ExpectedSaveCount = 0;
        const int ExpectedWriteCount = 0;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, null);
        int actualSaveCount = Images.SaveCount;
        int actualWriteCount = Repository.WriteCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedSaveCount, actualSaveCount);
        Assert.AreEqual(ExpectedWriteCount, actualWriteCount);
    }

    [TestMethod]
    public void ChangeBoardBackground_InvalidImageBytes_ReturnsInvalidImageWithoutSave()
    {
        ProfileImageData image = new ProfileImageData(
            Array.Empty<byte>(),
            PlayerImagePolicy.PngMediaType);
        PreferencesStatus expectedStatus = PreferencesStatus.InvalidImage;
        const int ExpectedSaveCount = 0;
        const int ExpectedWriteCount = 0;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        int actualSaveCount = Images.SaveCount;
        int actualWriteCount = Repository.WriteCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedSaveCount, actualSaveCount);
        Assert.AreEqual(ExpectedWriteCount, actualWriteCount);
    }

    [TestMethod]
    public void ChangeBoardBackground_InactiveAccount_ReturnsInactiveAccountWithoutSave()
    {
        Repository.IsActiveAccount = false;
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.InactiveAccount;
        const int ExpectedSaveCount = 0;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        int actualSaveCount = Images.SaveCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void ChangeBoardBackground_SaveImageRejected_ReturnsInvalidImageWithoutWrite()
    {
        Images.SaveResult = new ProfileResult<string>(ProfileStatus.InvalidImage);
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.InvalidImage;
        const int ExpectedWriteCount = 0;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        int actualWriteCount = Repository.WriteCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedWriteCount, actualWriteCount);
    }

    [TestMethod]
    public void ChangeBoardBackground_SaveAccessDenied_KeepsPreviousReference()
    {
        const string PreviousReference = "board-backgrounds/previous.jpg";
        Repository.StoredPreferences.BoardBackgroundReference = PreviousReference;
        Images.SaveFailure = new UnauthorizedAccessException("private-storage-location");
        ProfileImageData image = CreateValidPngImage();
        Action change = () => Service.ChangeBoardBackground(Session.SessionToken, image);

        Assert.Throws<UnauthorizedAccessException>(change);

        Assert.AreEqual(PreviousReference, Repository.StoredPreferences.BoardBackgroundReference);
    }

    [TestMethod]
    public void ChangeBoardBackground_AssociationReturnsFailure_DeletesImageAndReturnsStatus()
    {
        Repository.SetBoardBackgroundStatus = PreferencesStatus.InactiveAccount;
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.InactiveAccount;
        const string ExpectedDeletedReference =
            TestDoubles.PlayerImageRepositoryStub.DefaultImageReference;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        string actualDeletedReference = Images.DeletedReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(ExpectedDeletedReference, actualDeletedReference);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ChangeBoardBackground_AssociationFailure_KeepsBothImages(bool transactionCommitted)
    {
        Repository.StoredPreferences.BoardBackgroundReference = "board-backgrounds/previous.png";
        Repository.AssociationFailure = new IOException("Unconfirmed association.");
        Repository.CommitBeforeAssociationFailure = transactionCommitted;
        ProfileImageData image = CreateValidPngImage();
        Action update = () => Service.ChangeBoardBackground(Session.SessionToken, image);

        Assert.Throws<IOException>(update);
        int actualDeletes = Images.DeleteCount;

        Assert.AreEqual(0, actualDeletes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ChangeBoardBackground_AssociationFailure_PreservesOriginalException(
        bool transactionCommitted)
    {
        IOException expectedFailure = new IOException("Unconfirmed association.");
        Repository.AssociationFailure = expectedFailure;
        Repository.CommitBeforeAssociationFailure = transactionCommitted;
        Images.CleanupFailure = new UnauthorizedAccessException("Cleanup must not be attempted.");
        ProfileImageData image = CreateValidPngImage();
        Action update = () => Service.ChangeBoardBackground(Session.SessionToken, image);

        IOException actualFailure = Assert.Throws<IOException>(update);

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void ChangeBoardBackground_PreviousImageDeletionFails_KeepsConfirmedReference()
    {
        Repository.StoredPreferences.BoardBackgroundReference = "board-backgrounds/previous.png";
        Images.CleanupFailure = new IOException("Previous image deletion failed.");
        ProfileImageData image = CreateValidPngImage();
        Action update = () => Service.ChangeBoardBackground(Session.SessionToken, image);

        Assert.Throws<IOException>(update);
        string actualReference = Repository.StoredPreferences.BoardBackgroundReference;

        Assert.AreEqual(TestDoubles.PlayerImageRepositoryStub.DefaultImageReference,
            actualReference);
    }

    [TestMethod]
    public void ChangeBoardBackground_ValidReplacement_SavesDeletesPreviousAndReturnsSuccess()
    {
        const string ExpectedPreviousReference = "board-backgrounds/previous.png";
        Repository.StoredPreferences.BoardBackgroundReference = ExpectedPreviousReference;
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.Success;
        PlayerImageKind expectedKind = PlayerImageKind.BoardBackground;
        const string ExpectedStoredReference =
            TestDoubles.PlayerImageRepositoryStub.DefaultImageReference;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        PlayerImageKind? actualKind = Images.LastSavedKind;
        string actualDeletedReference = Images.DeletedReference;
        string actualStoredReference = Repository.StoredPreferences.BoardBackgroundReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedKind, actualKind);
        Assert.AreEqual(ExpectedPreviousReference, actualDeletedReference);
        Assert.AreEqual(ExpectedStoredReference, actualStoredReference);
    }

    [TestMethod]
    public void ChangeBoardBackground_SameReferenceReturned_DoesNotDeleteCurrentImage()
    {
        Repository.StoredPreferences.BoardBackgroundReference =
            TestDoubles.PlayerImageRepositoryStub.DefaultImageReference;
        ProfileImageData image = CreateValidPngImage();
        PreferencesStatus expectedStatus = PreferencesStatus.Success;
        string expectedDeletedReference = string.Empty;

        PreferencesStatus actualStatus = Service.ChangeBoardBackground(Session.SessionToken, image);
        string actualDeletedReference = Images.DeletedReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedDeletedReference, actualDeletedReference);
    }
}
