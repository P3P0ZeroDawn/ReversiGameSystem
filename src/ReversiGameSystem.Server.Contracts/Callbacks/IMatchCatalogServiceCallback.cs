using System.ServiceModel;

namespace ReversiGameSystem.Server.Contracts.Callbacks;

/// <summary>
/// Receives notifications when available or observable match lists change.
/// </summary>
[ServiceContract(Namespace = ContractNamespaces.Services)]
public interface IMatchCatalogServiceCallback
{
    /// <summary>
    /// Notifies a subscribed client that the available waiting lobbies list changed.
    /// </summary>
    [OperationContract(IsOneWay = true)]
    public void OnAvailableMatchesChanged();

    /// <summary>
    /// Notifies a subscribed client that the observable active matches list changed.
    /// </summary>
    [OperationContract(IsOneWay = true)]
    public void OnObservableMatchesChanged();
}
