using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Application.Players;
using ReversiGameSystem.Server.Domain.Accounts;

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
}
