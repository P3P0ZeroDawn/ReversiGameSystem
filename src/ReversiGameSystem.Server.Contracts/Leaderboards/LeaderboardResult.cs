using System;
using System.Runtime.Serialization;

namespace ReversiGameSystem.Server.Contracts.Leaderboards;

/// <summary>Contains valid query entries and reports omitted inconsistent matches.</summary>
[DataContract(Namespace = ContractNamespaces.Data)]
public sealed class LeaderboardResult
{
    /// <summary>Gets or sets the valid entries returned by the query.</summary>
    [DataMember(Order = 1, IsRequired = true)]
    public LeaderboardEntry[] Entries { get; set; } = Array.Empty<LeaderboardEntry>();

    /// <summary>Gets or sets whether inconsistent matches were excluded from this query.</summary>
    [DataMember(Order = 2)]
    public bool HasExcludedMatches { get; set; }
}
