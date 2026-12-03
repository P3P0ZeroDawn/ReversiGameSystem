using System;
using System.Runtime.Serialization;
using System.ServiceModel;
using System.ServiceModel.Channels;
using ReversiGameSystem.Server.Contracts;

namespace ReversiGameSystem.Server.ServiceApi;

/// <summary>Provides normalized correlation identifiers for server operations.</summary>
public static class CorrelationContext
{
    private const string HeaderName = "CorrelationId";

    /// <summary>Reads or creates the current WCF operation correlation identifier.</summary>
    /// <returns>The normalized identifier attached to the operation response.</returns>
    public static string GetOrCreate()
    {
        OperationContext? operationContext = OperationContext.Current;
        string? outgoingCorrelationId = Read(operationContext?.OutgoingMessageHeaders);
        string correlationId = outgoingCorrelationId
            ?? Read(operationContext?.IncomingMessageHeaders)
            ?? Guid.NewGuid().ToString("D");
        if (operationContext != null && outgoingCorrelationId == null)
        {
            operationContext.OutgoingMessageHeaders.RemoveAll(
                HeaderName,
                ContractNamespaces.Diagnostics);
            MessageHeader header = MessageHeader.CreateHeader(
                HeaderName,
                ContractNamespaces.Diagnostics,
                correlationId);
            operationContext.OutgoingMessageHeaders.Add(header);
        }

        return correlationId;
    }

    internal static string ReadOrGenerate()
    {
        OperationContext? operationContext = OperationContext.Current;
        return Read(operationContext?.OutgoingMessageHeaders)
            ?? Read(operationContext?.IncomingMessageHeaders)
            ?? Guid.NewGuid().ToString("D");
    }

    private static string? Read(MessageHeaders? headers)
    {
        if (headers == null)
        {
            return null;
        }

        try
        {
            int headerIndex = headers.FindHeader(HeaderName, ContractNamespaces.Diagnostics);
            if (headerIndex < 0)
            {
                return null;
            }

            string value = headers.GetHeader<string>(headerIndex);
            return Guid.TryParse(value, out Guid parsed)
                ? parsed.ToString("D")
                : null;
        }
        catch (Exception exception) when (exception is MessageHeaderException
                                            or SerializationException)
        {
            return null;
        }
    }
}
