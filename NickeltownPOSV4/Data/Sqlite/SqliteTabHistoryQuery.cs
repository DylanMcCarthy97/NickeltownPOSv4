using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Dapper;

namespace NickeltownPOSV4.Data.Sqlite;

public sealed class SqliteTabHistoryQuery : ITabHistoryQuery
{
    public const int DefaultPageSize = 150;

    public const int MaxPageSize = 500;

    private readonly SqliteConnectionFactory _factory;

    public SqliteTabHistoryQuery(SqliteConnectionFactory factory) => _factory = factory;

    public Task<TabHistoryQueryResult> QueryAsync(
        TabHistoryQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        return SqliteBackground.Run(() => QueryCore(request, cancellationToken), cancellationToken);
    }

    private TabHistoryQueryResult QueryCore(TabHistoryQueryRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.TabLegacyId)
            || !TabBoardRoute.TryParse(request.TabLegacyId.Trim(), out var routeLegacy, out var routePk))
        {
            return TabHistoryQueryResult.Empty;
        }

        var take = request.Take <= 0 ? DefaultPageSize : Math.Min(request.Take, MaxPageSize);
        var skip = Math.Max(0, request.Skip);
        var hasRange = request.StartInclusiveUtc is not null && request.EndExclusiveUtc is not null;
        string? startIso = null;
        string? endIso = null;
        if (hasRange)
        {
            startIso = request.StartInclusiveUtc!.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
            endIso = request.EndExclusiveUtc!.Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        using var conn = _factory.OpenConnection();
        var tabId = conn.ExecuteScalar<long?>(
            new CommandDefinition(
                """
                SELECT t.Id
                FROM Tabs t
                WHERE COALESCE(t.IsDeleted,0) = 0
                  AND ((@RouteLegacy IS NOT NULL AND t.LegacyId = @RouteLegacy) OR (@RoutePk IS NOT NULL AND t.Id = @RoutePk))
                LIMIT 1
                """,
                new { RouteLegacy = routeLegacy, RoutePk = routePk },
                cancellationToken: cancellationToken));
        if (tabId is null or 0)
        {
            return TabHistoryQueryResult.Empty;
        }

        var rangeClause = hasRange
            ? """
                  AND datetime(COALESCE(e.OccurredAt, e.CreatedAt)) >= datetime(@startIso)
                  AND datetime(COALESCE(e.OccurredAt, e.CreatedAt)) < datetime(@endIso)
              """
            : string.Empty;

        var total = conn.ExecuteScalar<int>(
            new CommandDefinition(
                $"""
                SELECT COUNT(*)
                FROM TabEntries e
                WHERE e.TabId = @tabId
                {rangeClause}
                """,
                new { tabId, startIso, endIso },
                cancellationToken: cancellationToken));

        if (total == 0)
        {
            return TabHistoryQueryResult.Empty;
        }

        var rows = conn.Query<TabHistoryEntryRow>(
            new CommandDefinition(
                $"""
                SELECT e.OccurredAt, e.CreatedAt, e.EntryType, e.Amount, e.Note, e.RawJson
                FROM TabEntries e
                WHERE e.TabId = @tabId
                {rangeClause}
                ORDER BY datetime(COALESCE(e.OccurredAt, e.CreatedAt)) DESC, e.Id DESC
                LIMIT @take OFFSET @skip
                """,
                new { tabId, startIso, endIso, take, skip },
                cancellationToken: cancellationToken));

        return new TabHistoryQueryResult
        {
            Rows = rows.AsList(),
            TotalCount = total,
        };
    }
}
