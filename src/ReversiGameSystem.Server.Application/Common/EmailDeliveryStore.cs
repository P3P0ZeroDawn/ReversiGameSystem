using System;
using System.Collections.Generic;

namespace ReversiGameSystem.Server.Application.Common;

public enum EmailDeliveryStatus
{
    Unknown = 0,
    Pending = 1,
    Sent = 2,
    Failed = 3
}

public sealed class EmailDeliveryStore
{
    private static readonly TimeSpan DefaultPendingRetention = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan TerminalStatusRetention = TimeSpan.FromMinutes(1);

    private readonly object _syncRoot = new object();
    private readonly Dictionary<string, (EmailDeliveryStatus Status, DateTime ExpiresAtUtc)>
        _records = new Dictionary<string, (EmailDeliveryStatus Status, DateTime ExpiresAtUtc)>(
            StringComparer.Ordinal);
    private readonly IUtcClock _clock;

    public EmailDeliveryStore(IUtcClock clock)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public void MarkPending(string correlationId, DateTime? expiresAtUtc)
    {
        DateTime utcNow = _clock.UtcNow;
        DateTime retentionExpiry = expiresAtUtc ?? utcNow.Add(DefaultPendingRetention);
        lock (_syncRoot)
        {
            RemoveExpiredRecords(utcNow);
            if (retentionExpiry <= utcNow)
            {
                return;
            }

            _records[correlationId] = (EmailDeliveryStatus.Pending, retentionExpiry);
        }
    }

    public void MarkSent(string correlationId)
    {
        UpdateTerminalStatus(correlationId, EmailDeliveryStatus.Sent);
    }

    public void MarkFailed(string correlationId)
    {
        UpdateTerminalStatus(correlationId, EmailDeliveryStatus.Failed);
    }

    public EmailDeliveryStatus GetStatus(string correlationId)
    {
        DateTime utcNow = _clock.UtcNow;
        EmailDeliveryStatus status = EmailDeliveryStatus.Unknown;
        lock (_syncRoot)
        {
            RemoveExpiredRecords(utcNow);
            if (_records.TryGetValue(
                correlationId,
                out (EmailDeliveryStatus Status, DateTime ExpiresAtUtc) record))
            {
                status = record.Status;
            }
        }

        return status;
    }

    private void UpdateTerminalStatus(string correlationId, EmailDeliveryStatus status)
    {
        DateTime utcNow = _clock.UtcNow;
        DateTime minimumExpiry = utcNow.Add(TerminalStatusRetention);
        lock (_syncRoot)
        {
            RemoveExpiredRecords(utcNow);
            DateTime retentionExpiry = minimumExpiry;
            if (_records.TryGetValue(
                correlationId,
                out (EmailDeliveryStatus Status, DateTime ExpiresAtUtc) existing)
                && existing.ExpiresAtUtc > minimumExpiry)
            {
                retentionExpiry = existing.ExpiresAtUtc;
            }

            _records[correlationId] = (status, retentionExpiry);
        }
    }

    private void RemoveExpiredRecords(DateTime utcNow)
    {
        List<string> expiredKeys = new List<string>();
        foreach (KeyValuePair<string, (EmailDeliveryStatus Status, DateTime ExpiresAtUtc)> entry
            in _records)
        {
            if (entry.Value.ExpiresAtUtc <= utcNow)
            {
                expiredKeys.Add(entry.Key);
            }
        }

        for (int index = 0; index < expiredKeys.Count; index++)
        {
            _records.Remove(expiredKeys[index]);
        }
    }
}
