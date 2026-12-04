using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Application.Preferences;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests.Application.PreferencesApplicationServiceTests;

[TestClass]
[TestCategory("Unit")]
public sealed class GetBoardBackgroundTests : PreferencesApplicationServiceTestBase
{
    [TestMethod]
    public void GetBoardBackground_InvalidSession_ReturnsInvalidSessionWithoutImageRead()
    {
        Sessions.RevokeSession(Session.SessionToken);
        PreferencesStatus expectedStatus = PreferencesStatus.InvalidSession;
        const int expectedImageReadCount = 0;

        PreferencesAccess access = Service.GetBoardBackground(Session.SessionToken);
        PreferencesStatus actualStatus = access.Status;
        int actualImageReadCount = Images.ReadCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreEqual(expectedImageReadCount, actualImageReadCount);
    }

    [TestMethod]
    public void GetBoardBackground_NoBackgroundReference_ReturnsNullImageWithoutImageRead()
    {
        Repository.StoredPreferences.BoardBackgroundReference = string.Empty;
        PreferencesStatus expectedStatus = PreferencesStatus.Success;
        const int expectedImageReadCount = 0;

        PreferencesAccess access = Service.GetBoardBackground(Session.SessionToken);
        PreferencesStatus actualStatus = access.Status;
        ProfileImageData? actualImage = access.BackgroundImage;
        int actualImageReadCount = Images.ReadCount;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.IsNull(actualImage);
        Assert.AreEqual(expectedImageReadCount, actualImageReadCount);
    }

    [TestMethod]
    public void GetBoardBackground_DisabledBackgroundWithReference_ReturnsStoredImage()
    {
        const string expectedReference = "board-backgrounds/custom.png";
        Repository.StoredPreferences.UseCustomBoardBackground = false;
        Repository.StoredPreferences.BoardBackgroundReference = expectedReference;
        PreferencesStatus expectedStatus = PreferencesStatus.Success;
        ProfileImageData expectedImage = Images.StoredImage;

        PreferencesAccess access = Service.GetBoardBackground(Session.SessionToken);
        PreferencesStatus actualStatus = access.Status;
        ProfileImageData? actualImage = access.BackgroundImage;
        string actualReference = Images.LastReadReference;

        Assert.AreEqual(expectedStatus, actualStatus);
        Assert.AreSame(expectedImage, actualImage);
        Assert.AreEqual(expectedReference, actualReference);
    }
    [TestMethod]
    public void GetBoardBackground_StorageFailure_AttachesAffectedAccount()
    {
        const long RequestingAccountId = 17;
        AuthenticatedSession requestingSession = TestSessionHelper.CreateSession(
            Sessions, RequestingAccountId, "BackgroundReader", "es-MX");
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;
        Images.ReadFailure = new IOException("private-storage-location");
        Action read = () => Service.GetBoardBackground(requestingSession.SessionToken);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(RequestingAccountId,
            actualFailure.Data[FailureContext.AffectedAccountIdKey]);
    }

    [TestMethod]
    public void GetBoardBackground_StorageFailure_PreservesOriginalException()
    {
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;
        IOException expectedFailure = new IOException("private-storage-location");
        Images.ReadFailure = expectedFailure;
        Action read = () => Service.GetBoardBackground(Session.SessionToken);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void GetBoardBackground_AccessDenied_AttachesAffectedAccount()
    {
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;
        Images.ReadFailure = new UnauthorizedAccessException("private-storage-location");
        Action read = () => Service.GetBoardBackground(Session.SessionToken);

        UnauthorizedAccessException actualFailure =
            Assert.Throws<UnauthorizedAccessException>(read);

        Assert.AreEqual(Session.AccountId,
            actualFailure.Data[FailureContext.AffectedAccountIdKey]);
    }

    [TestMethod]
    public void GetBoardBackground_AccessDenied_PreservesOriginalException()
    {
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;
        UnauthorizedAccessException expectedFailure =
            new UnauthorizedAccessException("private-storage-location");
        Images.ReadFailure = expectedFailure;
        Action read = () => Service.GetBoardBackground(Session.SessionToken);

        UnauthorizedAccessException actualFailure =
            Assert.Throws<UnauthorizedAccessException>(read);

        Assert.AreSame(expectedFailure, actualFailure);
    }

    [TestMethod]
    public void GetBoardBackground_StorageFailure_PreservesImageFailureReason()
    {
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;
        IOException expectedFailure = new IOException("private-storage-location");
        expectedFailure.Data[FailureContext.ImageFailureReasonKey] =
            ImageFailureReason.InvalidReference;
        Images.ReadFailure = expectedFailure;
        Action read = () => Service.GetBoardBackground(Session.SessionToken);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(ImageFailureReason.InvalidReference,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void GetBoardBackground_InactiveAccount_DoesNotReadImage()
    {
        Repository.IsActiveAccount = false;
        Repository.StoredPreferences.BoardBackgroundReference =
            PlayerImageRepositoryStub.DefaultImageReference;

        Service.GetBoardBackground(Session.SessionToken);
        int actualReads = Images.ReadCount;

        Assert.AreEqual(0, actualReads);
    }

}
