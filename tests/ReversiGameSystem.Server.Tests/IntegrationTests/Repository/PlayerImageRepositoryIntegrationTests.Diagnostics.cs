using System;
using System.IO;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Accounts;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Domain.Accounts;
using ReversiGameSystem.Server.Persistence.Players;

namespace ReversiGameSystem.Server.Tests.IntegrationTests.Repository;

public sealed partial class PlayerImageRepositoryIntegrationTests
{
    [TestMethod]
    public void ReadImage_MissingFile_ReportsMissingFileReason()
    {
        string reference = ProfilePrefix + Guid.NewGuid().ToString("N") + ".jpg";
        Action read = () => _repository.ReadImage(reference);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(ImageFailureReason.FileNotFound,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(PlayerImagePolicy.MaximumFileBytes + 1L)]
    public void ReadImage_InvalidFileSize_ReportsInvalidSizeReason(long length)
    {
        Directory.CreateDirectory(_root);
        string fileName = Guid.NewGuid().ToString("N") + ".jpg";
        using (FileStream file = File.Create(Path.Combine(_root, fileName)))
        {
            file.SetLength(length);
        }
        Action read = () => _repository.ReadImage(ProfilePrefix + fileName);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(ImageFailureReason.InvalidSize,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void ReadImage_InvalidStoredContent_ReportsInvalidContentReason()
    {
        Directory.CreateDirectory(_root);
        string fileName = Guid.NewGuid().ToString("N") + ".jpg";
        File.WriteAllBytes(Path.Combine(_root, fileName), new byte[] { 1, 2, 3 });
        Action read = () => _repository.ReadImage(ProfilePrefix + fileName);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(ImageFailureReason.InvalidContent,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    [DataRow("prototype/avatar.jpg")]
    [DataRow("profile-images/../avatar.jpg")]
    public void ReadImage_InvalidStoredReference_ReportsInvalidReferenceReason(string reference)
    {
        Action read = () => _repository.ReadImage(reference);

        IOException actualFailure = Assert.Throws<IOException>(read);

        Assert.AreEqual(ImageFailureReason.InvalidReference,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }
    [TestMethod]
    public void SaveImage_DirectoryBlockedByFile_ReportsWriteFailure()
    {
        Directory.CreateDirectory(_root);
        string blockedDirectory = Path.Combine(_root, "blocked-storage");
        File.WriteAllText(blockedDirectory, string.Empty);
        PlayerImageRepository repository = new PlayerImageRepository(blockedDirectory);
        byte[] content = Convert.FromBase64String(MinimalPngBase64);
        Action save = () => repository.SaveImage(
            new ProfileImageData(content, PngMediaType), PlayerImageKind.Profile);

        IOException actualFailure = Assert.Throws<IOException>(save);

        Assert.AreEqual(ImageFailureReason.WriteFailure,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void WriteImageFile_DestinationExists_RemovesTemporaryFile()
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".jpg");
        byte[] originalContent = new byte[] { 1, 2, 3 };
        File.WriteAllBytes(path, originalContent);

        CaptureImageWriteFailure(new byte[] { 4, 5, 6 }, path);
        string[] actualTemporaryFiles = Directory.GetFiles(_root, "*.tmp");

        Assert.AreEqual(0, actualTemporaryFiles.Length);
    }

    [TestMethod]
    public void WriteImageFile_DestinationExists_PreservesPreviousContent()
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".jpg");
        byte[] expectedContent = new byte[] { 1, 2, 3 };
        File.WriteAllBytes(path, expectedContent);

        CaptureImageWriteFailure(new byte[] { 4, 5, 6 }, path);
        byte[] actualContent = File.ReadAllBytes(path);

        CollectionAssert.AreEqual(expectedContent, actualContent);
    }

    [TestMethod]
    public void WriteImageFile_DestinationExists_ReportsWriteFailure()
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".jpg");
        File.WriteAllBytes(path, new byte[] { 1 });

        Exception actualFailure = CaptureImageWriteFailure(new byte[] { 2 }, path);

        Assert.AreEqual(ImageFailureReason.WriteFailure,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void WriteImageFile_TemporaryFileLocked_PreservesBothFailures()
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".jpg");
        AggregateException actualFailure;

        using (FileStream lockedTemporary = new FileStream(
            path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            actualFailure = (AggregateException)CaptureImageWriteFailure(new byte[] { 1 }, path);
        }

        Assert.AreEqual(2, actualFailure.InnerExceptions.Count);
    }

    [TestMethod]
    [DataRow(0, ImageFailureReason.WriteFailure)]
    [DataRow(1, ImageFailureReason.DeleteFailure)]
    public void WriteImageFile_TemporaryFileLocked_ReportsEachFailureReason(
        int failureIndex, ImageFailureReason expectedReason)
    {
        Directory.CreateDirectory(_root);
        string path = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".jpg");
        AggregateException actualFailure;

        using (FileStream lockedTemporary = new FileStream(
            path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            actualFailure = (AggregateException)CaptureImageWriteFailure(new byte[] { 1 }, path);
        }
        Exception actualCause = actualFailure.InnerExceptions[failureIndex];

        Assert.AreEqual(expectedReason, actualCause.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void DeleteImage_LockedFile_ReportsDeleteFailure()
    {
        Directory.CreateDirectory(_root);
        string fileName = Guid.NewGuid().ToString("N") + ".jpg";
        using FileStream lockedImage = new FileStream(
            Path.Combine(_root, fileName), FileMode.Create, FileAccess.Write, FileShare.None);
        Action delete = () => _repository.DeleteImage(ProfilePrefix + fileName);

        IOException actualFailure = Assert.Throws<IOException>(delete);

        Assert.AreEqual(ImageFailureReason.DeleteFailure,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void DeleteImage_ReadOnlyFile_ReportsAccessDenied()
    {
        Directory.CreateDirectory(_root);
        string fileName = Guid.NewGuid().ToString("N") + ".jpg";
        string path = Path.Combine(_root, fileName);
        File.WriteAllBytes(path, new byte[] { 1 });
        File.SetAttributes(path, FileAttributes.ReadOnly);
        Action delete = () => _repository.DeleteImage(ProfilePrefix + fileName);
        try
        {
            UnauthorizedAccessException actualFailure =
                Assert.Throws<UnauthorizedAccessException>(delete);

            Assert.AreEqual(ImageFailureReason.AccessDenied,
                actualFailure.Data[FailureContext.ImageFailureReasonKey]);
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [TestMethod]
    public void DeleteImage_InvalidReference_PreservesInvalidReferenceReason()
    {
        Action delete = () => _repository.DeleteImage("profile-images/../image.jpg");

        IOException actualFailure = Assert.Throws<IOException>(delete);

        Assert.AreEqual(ImageFailureReason.InvalidReference,
            actualFailure.Data[FailureContext.ImageFailureReasonKey]);
    }

    [TestMethod]
    public void DeleteImage_MissingFile_CompletesWithoutFailure()
    {
        Directory.CreateDirectory(_root);
        string fileName = Guid.NewGuid().ToString("N") + ".jpg";

        _repository.DeleteImage(ProfilePrefix + fileName);
        int actualFileCount = Directory.GetFiles(_root).Length;

        Assert.AreEqual(0, actualFileCount);
    }

    private static Exception CaptureImageWriteFailure(byte[] content, string path)
    {
        MethodInfo write = typeof(PlayerImageRepository).GetMethod("WriteImageFile",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("The atomic image writer was not found.");
        Action save = () => write.Invoke(null, new object[] { content, path });
        TargetInvocationException invocationFailure =
            Assert.Throws<TargetInvocationException>(save);
        return invocationFailure.InnerException
            ?? throw new InvalidOperationException("The image writer did not report its cause.");
    }

}
