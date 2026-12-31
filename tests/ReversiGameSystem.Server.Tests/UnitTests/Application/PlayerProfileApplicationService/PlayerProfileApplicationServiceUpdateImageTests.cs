using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Domain.Accounts;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PlayerProfileApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class PlayerProfileApplicationServiceUpdateImageTests
    : PlayerProfileApplicationServiceTestBase
{
    [TestMethod]
    public void UpdateImage_MissingSessionToken_ReturnsMissingSessionTokenWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.MissingSessionToken;
        int expectedSaveCount = 0;

        ProfileStatus actualStatus = Service.UpdateImage(" ", Images.StoredImage);
        int actualSaveCount = Images.SaveCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void UpdateImage_InvalidSession_ReturnsInvalidSessionWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.InvalidSession;
        int expectedSaveCount = 0;

        ProfileStatus actualStatus = Service.UpdateImage("invalid-token", Images.StoredImage);
        int actualSaveCount = Images.SaveCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void UpdateImage_NullImage_ReturnsInvalidImageWithoutSaving()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        ProfileStatus expectedStatus = ProfileStatus.InvalidImage;
        int expectedSaveCount = 0;

        ProfileStatus actualStatus = Service.UpdateImage(token, null);
        int actualSaveCount = Images.SaveCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void UpdateImage_InactiveCaller_ReturnsInactiveAccountWithoutSaving()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>(ProfileStatus.AccountNotFound);
        ProfileStatus expectedStatus = ProfileStatus.InactiveAccount;
        int expectedSaveCount = 0;

        ProfileStatus actualStatus = Service.UpdateImage(token, Images.StoredImage);
        int actualSaveCount = Images.SaveCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedSaveCount, actualSaveCount);
    }

    [TestMethod]
    public void UpdateImage_SaveImageFails_ReturnsFailureWithoutUpdatingProfile()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        ProfileStatus expectedStatus = ProfileStatus.InvalidImage;
        Images.SaveResult = new ProfileResult<string>(expectedStatus);
        int expectedSetCalls = 0;

        ProfileStatus actualStatus = Service.UpdateImage(token, Images.StoredImage);
        int actualSetCalls = Profiles.SetProfileImageCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedSetCalls, actualSetCalls);
    }

    [TestMethod]
    public void UpdateImage_SaveAccessDenied_KeepsPreviousReference()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        const string PreviousReference = "profile-images/previous.jpg";
        Profiles.ImageReferenceResult = new ProfileResult<string>(PreviousReference);
        Images.SaveFailure = new UnauthorizedAccessException("private-storage-location");
        Action update = () => Service.UpdateImage(token, Images.StoredImage);

        Assert.Throws<UnauthorizedAccessException>(update);

        Assert.AreEqual(PreviousReference, Profiles.ImageReferenceResult.Value);
    }

    [TestMethod]
    public void UpdateImage_SetProfileImageRejected_DeletesNewImageAndReturnsStatus()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        string expectedDeletedReference = "profiles/new.png";
        Images.SaveResult = new ProfileResult<string>(expectedDeletedReference);
        ProfileStatus expectedStatus = ProfileStatus.InactiveAccount;
        Profiles.SetProfileImageResult = expectedStatus;

        ProfileStatus actualStatus = Service.UpdateImage(token, Images.StoredImage);
        string actualDeletedReference = Images.DeletedReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedDeletedReference, actualDeletedReference);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UpdateImage_AssociationFailure_KeepsBothImages(bool transactionCommitted)
    {
        string sessionToken = AddAuthenticatedSession(10L, "PlayerTen");
        Images.SaveResult = new ProfileResult<string>("profiles/new.png");
        Profiles.SetProfileImageFailure = new InvalidOperationException("Unconfirmed association.");
        Profiles.CommitBeforeAssociationFailure = transactionCommitted;
        Action update = () => Service.UpdateImage(sessionToken, Images.StoredImage);

        Assert.Throws<InvalidOperationException>(update);
        int actualDeletes = Images.DeleteCount;

        Assert.AreEqual(0, actualDeletes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void UpdateImage_AssociationFailure_PreservesOriginalException(bool transactionCommitted)
    {
        string sessionToken = AddAuthenticatedSession(10L, "PlayerTen");
        Images.SaveResult = new ProfileResult<string>("profiles/new.png");
        InvalidOperationException expectedFailure =
            new InvalidOperationException("Unconfirmed association.");
        Profiles.SetProfileImageFailure = expectedFailure;
        Profiles.CommitBeforeAssociationFailure = transactionCommitted;
        Images.CleanupFailure = new IOException("Cleanup must not be attempted.");
        Action update = () => Service.UpdateImage(sessionToken, Images.StoredImage);

        InvalidOperationException actualFailure = Assert.Throws<InvalidOperationException>(update);

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void UpdateImage_PreviousImageDeletionFails_KeepsConfirmedReference()
    {
        string sessionToken = AddAuthenticatedSession(10L, "PlayerTen");
        const string ExpectedReference = "profiles/new.png";
        Images.SaveResult = new ProfileResult<string>(ExpectedReference);
        Images.CleanupFailure = new IOException("Previous image deletion failed.");
        Action update = () => Service.UpdateImage(sessionToken, Images.StoredImage);

        Assert.Throws<IOException>(update);
        string? actualReference = Profiles.ImageReferenceResult.Value;

        Assert.AreEqual(ExpectedReference, actualReference);
    }

    [TestMethod]
    public void UpdateImage_ValidReplacement_UpdatesProfileAndDeletesPreviousImage()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        string expectedPreviousReference = "profiles/old.png";
        string expectedNewReference = "profiles/new.png";
        Profiles.ImageReferenceResult = new ProfileResult<string>(expectedPreviousReference);
        Images.SaveResult = new ProfileResult<string>(expectedNewReference);
        ProfileStatus expectedStatus = ProfileStatus.Success;
        PlayerImageKind expectedKind = PlayerImageKind.Profile;

        ProfileStatus actualStatus = Service.UpdateImage(token, Images.StoredImage);
        string actualSavedReference = Profiles.LastImageReference;
        string actualDeletedReference = Images.DeletedReference;
        PlayerImageKind? actualKind = Images.LastSavedKind;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedNewReference, actualSavedReference);
        Assert.AreEqual(expectedPreviousReference, actualDeletedReference);
        Assert.AreEqual(expectedKind, actualKind);
    }

    [TestMethod]
    public void UpdateImage_NoPreviousImage_UpdatesProfileWithoutDeleting()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>(string.Empty);
        string expectedNewReference = "profiles/new.png";
        Images.SaveResult = new ProfileResult<string>(expectedNewReference);
        ProfileStatus expectedStatus = ProfileStatus.Success;
        string expectedDeletedReference = string.Empty;

        ProfileStatus actualStatus = Service.UpdateImage(token, Images.StoredImage);
        string actualDeletedReference = Images.DeletedReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedDeletedReference, actualDeletedReference);
    }
}
