using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NickeltownPOSV4.Data.Sqlite;

public sealed class TabHistoryEntryRow
{
    public string? OccurredAt { get; set; }

    public string? CreatedAt { get; set; }

    public string? EntryType { get; set; }

    public decimal? Amount { get; set; }

    public string? Note { get; set; }

    /// <summary>Optional JSON payload (V4 drink lines, imported V2 ledger rows, etc.).</summary>
    public string? RawJson { get; set; }
}

public sealed class TabHistoryQueryRequest
{
    public required string TabLegacyId { get; init; }

    public DateTimeOffset? StartInclusiveUtc { get; init; }

    public DateTimeOffset? EndExclusiveUtc { get; init; }

    public int Skip { get; init; }

    public int Take { get; init; } = 150;
}

public sealed class TabHistoryQueryResult
{
    public IReadOnlyList<TabHistoryEntryRow> Rows { get; init; } = Array.Empty<TabHistoryEntryRow>();

    public int TotalCount { get; init; }

    public static TabHistoryQueryResult Empty { get; } = new();
}

public interface ITabHistoryQuery
{
    /// <summary>
    /// Newest-first ledger page for a board tab. When both bounds are set, the effective
    /// timestamp (<c>OccurredAt</c> or <c>CreatedAt</c>) must fall in
    /// <c>[startInclusive, endExclusive)</c> (UTC instants).
    /// </summary>
    Task<TabHistoryQueryResult> QueryAsync(
        TabHistoryQueryRequest request,
        CancellationToken cancellationToken = default);
}
