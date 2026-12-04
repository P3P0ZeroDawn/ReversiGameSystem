using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PlayerProfileApplicationService;

[TestClass]
[TestCategory("Unit")]
public sealed class PlayerProfileApplicationServiceGetImageTests
    : PlayerProfileApplicationServiceTestBase
{
    [TestMethod]
    public void GetImage_MissingSessionToken_ReturnsMissingSessionTokenWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.MissingSessionToken;
        int expectedCallCount = 0;

        GetProfileImageResult actualResult = Service.GetImage(" ", null);
        ProfileStatus actualStatus = actualResult.Status;
        int actualCallCount = Profiles.GetImageReferenceCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void GetImage_InvalidSession_ReturnsInvalidSessionWithoutRepositoryCall()
    {
        ProfileStatus expectedStatus = ProfileStatus.InvalidSession;
        int expectedCallCount = 0;

        GetProfileImageResult actualResult = Service.GetImage("invalid-token", null);
        ProfileStatus actualStatus = actualResult.Status;
        int actualCallCount = Profiles.GetImageReferenceCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-2L)]
    public void GetImage_NonPositiveTargetAccountId_ReturnsInvalidAccountIdWithoutRepositoryCall(
        long targetAccountId)
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        ProfileStatus expectedStatus = ProfileStatus.InvalidAccountId;
        int expectedCallCount = 0;

        GetProfileImageResult actualResult = Service.GetImage(token, targetAccountId);
        ProfileStatus actualStatus = actualResult.Status;
        int actualCallCount = Profiles.GetImageReferenceCalls;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedCallCount, actualCallCount);
    }

    [TestMethod]
    public void GetImage_OwnReferenceUnavailable_ReturnsInactiveAccountWithoutReadingImage()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>(ProfileStatus.AccountNotFound);
        ProfileStatus expectedStatus = ProfileStatus.InactiveAccount;
        int expectedReadCount = 0;

        GetProfileImageResult actualResult = Service.GetImage(token, null);
        ProfileStatus actualStatus = actualResult.Status;
        int actualReadCount = Images.ReadCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedReadCount, actualReadCount);
    }

    [TestMethod]
    public void GetImage_OtherAccountWithInactiveCaller_ReturnsInactiveAccountWithoutReadingImage()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.IsActiveResult = false;
        ProfileStatus expectedStatus = ProfileStatus.InactiveAccount;
        int expectedReadCount = 0;

        GetProfileImageResult actualResult = Service.GetImage(token, 20L);
        ProfileStatus actualStatus = actualResult.Status;
        int actualReadCount = Images.ReadCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedReadCount, actualReadCount);
    }

    [TestMethod]
    public void GetImage_EmptyImageReference_ReturnsSuccessWithNullImageWithoutReadingFile()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>(string.Empty);
        ProfileStatus expectedStatus = ProfileStatus.Success;
        int expectedReadCount = 0;

        GetProfileImageResult actualResult = Service.GetImage(token, null);
        ProfileStatus actualStatus = actualResult.Status;
        ProfileImageData? actualImage = actualResult.Image;
        int actualReadCount = Images.ReadCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.IsNull(actualImage);
        Assert.AreEqual(expectedReadCount, actualReadCount);
    }

    [TestMethod]
    public void GetImage_ValidReference_ReadsAndReturnsImage()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        string expectedReference = "profiles/avatar.png";
        Profiles.ImageReferenceResult = new ProfileResult<string>(expectedReference);
        ProfileStatus expectedStatus = ProfileStatus.Success;
        ProfileImageData expectedImage = Images.StoredImage;

        GetProfileImageResult actualResult = Service.GetImage(token, null);
        ProfileStatus actualStatus = actualResult.Status;
        ProfileImageData? actualImage = actualResult.Image;
        string actualReadReference = Images.LastReadReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreSame(expectedImage, actualImage);
        Assert.AreEqual(expectedReference, actualReadReference);
    }

    [TestMethod]
    [DataRow(null, 10L)]
    [DataRow(20L, 20L)]
    public void GetImage_StorageFailure_AttachesAffectedAccount(
        long? targetAccountId, long expectedAccountId)
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>("profile-images/avatar.jpg");
        Images.ReadFailure = new IOException("private-storage-location");
        Action read = () => Service.GetImage(token, targetAccountId);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(expectedAccountId, actualFailure.Data[FailureContext.AffectedAccountIdKey]);
    }

    [TestMethod]
    public void GetImage_StorageFailure_PreservesOriginalException()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>("profile-images/avatar.jpg");
        IOException expectedFailure = new IOException("private-storage-location");
        Images.ReadFailure = expectedFailure;
        Action read = () => Service.GetImage(token, null);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void GetImage_AccessDenied_AttachesAffectedAccount()
    {
        string token = AddAuthenticatedSession(10L, "PlayerTen");
        Profiles.ImageReferenceResult = new ProfileResult<string>("profile-images/avatar.jpg");
        Images.ReadFailure = new UnauthorizedAccessException("private-storage-location");
        Action read = () => Service.GetImage(token, 20L);

        UnauthorizedAccessException actualFailure =
            Assert.Throws<UnauthorizedAccessException>(read);

        Assert.AreEqual(20L, actualFailure.Data[FailureContext.AffectedAccountIdKey]);
    }
}
