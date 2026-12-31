using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ReversiGameSystem.Features.Leaderboards;
using ReversiGameSystem.Leaderboards;

namespace ReversiGameSystem.Client.Tests;

public sealed partial class LeaderboardViewModelTests
{
    [TestMethod]
    public async Task LoadLeaderboard_PartialResponse_PreservesValidRows()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.HasExcludedMatches = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();

        await model.LoadLeaderboard(ReopenedLeaderboardEntryLimit);

        Assert.HasCount(1, model.Rows);
    }

    [TestMethod]
    public async Task LoadLeaderboard_PartialResponse_ReportsExclusions()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.HasExcludedMatches = true;
        LeaderboardViewModel model = CreateLeaderboardViewModel(host.CreateClient());
        model.EnableLeaderboardLoading();

        await model.LoadLeaderboard(ReopenedLeaderboardEntryLimit);

        Assert.IsTrue(model.HasExcludedMatches);
    }

    [TestMethod]
    public async Task LoadLeaderboard_CleanResponseAfterPartial_ClearsExclusions()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.HasExcludedMatches = true;
        LeaderboardClient client = host.CreateClient();
        await client.LoadLeaderboard(ReopenedLeaderboardEntryLimit);
        host.Service.HasExcludedMatches = false;

        await client.LoadLeaderboard(ReopenedLeaderboardEntryLimit);

        Assert.IsFalse(client.HasExcludedMatches);
    }

    [TestMethod]
    public async Task LoadLeaderboard_RejectedResponseAfterPartial_PreservesExclusions()
    {
        using LeaderboardHost host = new LeaderboardHost();
        host.Service.HasExcludedMatches = true;
        LeaderboardClient client = host.CreateClient();
        await client.LoadLeaderboard(ReopenedLeaderboardEntryLimit);

        await client.LoadLeaderboard(0);

        Assert.IsTrue(client.HasExcludedMatches);
    }
}
