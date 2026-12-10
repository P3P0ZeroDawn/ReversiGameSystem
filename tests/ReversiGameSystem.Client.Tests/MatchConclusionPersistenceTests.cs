using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Matches;
using Proxy = ReversiGameSystem.ServerProxy;

namespace ReversiGameSystem.Client.Tests;

[TestClass]
public sealed class MatchConclusionPersistenceTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void MapState_Conclusion_PreservesPersistenceNotice(bool pending)
    {
        Proxy.MatchStateSnapshot snapshot = new Proxy.MatchStateSnapshot
        {
            Board = Array.Empty<Proxy.BoardCellState>(),
            State = Proxy.MatchState.Finished,
            Conclusion = new Proxy.MatchConclusion
            {
                Reason = Proxy.MatchEndReason.Abandonment,
                IsPersistencePending = pending
            }
        };

        MatchStateSnapshot state = MatchContractMapper.MapState(snapshot);

        Assert.AreEqual(pending, state.Conclusion?.IsPersistencePending);
    }
}
