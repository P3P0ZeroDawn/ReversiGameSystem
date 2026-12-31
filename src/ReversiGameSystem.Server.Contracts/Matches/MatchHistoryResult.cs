using System;
using System.Runtime.Serialization;

namespace ReversiGameSystem.Server.Contracts.Matches;

/// <summary>Contains valid query entries and reports omitted inconsistent matches.</summary>
[DataContract(Namespace = ContractNamespaces.Data)]
public sealed class MatchHistoryResult
{
    /// <summary>Gets or sets the valid entries returned by the query.</summary>
    [DataMember(Order = 1, IsRequired = true)]
    public MatchSummary[] Matches { get; set; } = Array.Empty<MatchSummary>();

    /// <summary>Gets or sets whether inconsistent matches were excluded from this query.</summary>
    [DataMember(Order = 2)]
    public bool HasExcludedMatches { get; set; }

    /// <summary>Indicates whether the returned history includes inconclusive matches.</summary>
    [DataMember(Order = 3, EmitDefaultValue = false)]
    public bool HasInconclusiveMatches { get; set; }
}
