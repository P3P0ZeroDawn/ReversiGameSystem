using System;
using System.Runtime.Serialization;

namespace ReversiGameSystem.Server.Contracts.Accounts;

/// <summary>
/// Describes a verification code issued for registration or login, including optional delivery
/// tracking metadata when available.
/// </summary>
[DataContract(Namespace = ContractNamespaces.Data)]
public sealed class IssuedVerificationCode
{
    /// <summary>
    /// Gets or sets the UTC expiration instant of the active verification code.
    /// </summary>
    [DataMember(Order = 1, IsRequired = true)]
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>
    /// Gets or sets whether an existing unexpired verification code was reused without queueing a
    /// new email.
    /// </summary>
    [DataMember(Order = 2, EmitDefaultValue = false)]
    public bool IsReused { get; set; }

    /// <summary>
    /// Gets or sets the correlation identifier of the original queued email when available for
    /// delivery-status lookup.
    /// </summary>
    [DataMember(Order = 3, EmitDefaultValue = false)]
    public string? EmailCorrelationId { get; set; }
}
