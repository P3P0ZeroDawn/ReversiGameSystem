using System.Runtime.Serialization;

namespace ReversiGameSystem.Server.Contracts.Accounts;

/// <summary>
/// Defines the tracked delivery state of a queued email message.
/// </summary>
[DataContract(Namespace = ContractNamespaces.Data)]
public enum EmailDeliveryStatus
{
    /// <summary>
    /// Indicates that no active delivery record matches the supplied correlation identifier.
    /// </summary>
    [EnumMember]
    Unknown = 0,

    /// <summary>
    /// Indicates that the email message is queued or awaiting provider confirmation.
    /// </summary>
    [EnumMember]
    Pending = 1,

    /// <summary>
    /// Indicates that the email provider accepted the message for delivery.
    /// </summary>
    [EnumMember]
    Sent = 2,

    /// <summary>
    /// Indicates that delivery failed permanently, expired, or exhausted retries.
    /// </summary>
    [EnumMember]
    Failed = 3
}
