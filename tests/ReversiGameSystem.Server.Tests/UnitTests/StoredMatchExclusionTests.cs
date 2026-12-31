using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Server.Application.Common;
using ReversiGameSystem.Server.Persistence.Matches;
using ReversiGameSystem.Server.Persistence.Model;
using ReversiGameSystem.Server.Tests.TestDoubles;

namespace ReversiGameSystem.Server.Tests.UnitTests;

[TestClass]
public sealed class StoredMatchExclusionTests
{
    [TestMethod]
    public void MapValidMatches_InvalidMatch_ReportsIdentifiedExclusionOnce()
    {
        GameMatch invalid = StoredMatchTestData.CreateFinished();
        invalid.matchId = 42;
        invalid.endReasonCode = null!;
        List<InvalidDataException> reports = new List<InvalidDataException>();

        MatchDatabase.MapValidMatches(new[] { invalid }, reports.Add);

        Assert.AreEqual(42L, reports.Single().Data[FailureContext.MatchIdKey]);
    }

    [TestMethod]
    public void IsValidationFailure_UnrelatedInvalidDataException_ReturnsFalse()
    {
        InvalidDataException unrelated = new InvalidDataException("Unrelated storage failure.");

        bool actual = StoredMatchValidator.IsValidationFailure(unrelated);

        Assert.IsFalse(actual);
    }

    [TestMethod]
    public void MapValidMatches_EnumerationFailure_PropagatesUnrelatedFailure()
    {
        IEnumerable<GameMatch> ReadMatches()
        {
            yield return StoredMatchTestData.CreateFinished();
            throw new InvalidDataException("Unrelated storage failure.");
        }

        Assert.Throws<InvalidDataException>(
            () => MatchDatabase.MapValidMatches(ReadMatches(), null));
    }
}
