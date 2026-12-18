using Dapper;
using NickeltownPOSV4.Data.Sqlite;
using NickeltownPOSV4.ViewModels;
using Xunit;

namespace NickeltownPOSV4.Tests;

public sealed class TabHistoryQueryTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"ntpos_tabhist_{Guid.NewGuid():N}.db");
    private readonly SqliteConnectionFactory _factory;
    private readonly SqliteTabHistoryQuery _query;

    public TabHistoryQueryTests()
    {
        _factory = new SqliteConnectionFactory(_path);
        new DatabaseInitializer(_factory).InitializeAsync().GetAwaiter().GetResult();
        _query = new SqliteTabHistoryQuery(_factory);
        SeedTab("smith");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
            // temp db may still be pooled briefly
        }
    }

    [Fact]
    public void SchemaInit_CreatesTabHistoryOccurredAtIndex()
    {
        using var db = _factory.OpenConnection();
        Assert.Equal(1, db.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = 'IX_TabEntries_TabId_OccurredAt'"));
    }

    [Fact]
    public async Task Query_PagesNewestFirst_AndReportsTotal()
    {
        InsertEntry("smith", Utc(2026, 12, 18, 10), "Drink", 6m, "GN 1");
        InsertEntry("smith", Utc(2026, 12, 18, 11), "Drink", 6m, "GN 2");
        InsertEntry("smith", Utc(2026, 12, 18, 12), "Drink", 6m, "GN 3");
        InsertEntry("smith", Utc(2026, 12, 18, 13), "Drink", 6m, "GN 4");
        InsertEntry("smith", Utc(2026, 12, 18, 14), "Drink", 6m, "GN 5");

        var first = await _query.QueryAsync(new TabHistoryQueryRequest
        {
            TabLegacyId = "smith",
            Skip = 0,
            Take = 2,
        });
        Assert.Equal(5, first.TotalCount);
        Assert.Equal(2, first.Rows.Count);
        Assert.Equal("GN 5", first.Rows[0].Note);
        Assert.Equal("GN 4", first.Rows[1].Note);

        var second = await _query.QueryAsync(new TabHistoryQueryRequest
        {
            TabLegacyId = "smith",
            Skip = 2,
            Take = 2,
        });
        Assert.Equal(5, second.TotalCount);
        Assert.Equal(2, second.Rows.Count);
        Assert.Equal("GN 3", second.Rows[0].Note);
        Assert.Equal("GN 2", second.Rows[1].Note);
    }

    [Fact]
    public async Task Query_Range_ExcludesOlderMonths()
    {
        InsertEntry("smith", Utc(2026, 11, 30, 22), "Drink", 6m, "November");
        InsertEntry("smith", Utc(2026, 12, 1, 1), "Drink", 6m, "December");

        var decemberStart = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var januaryStart = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var page = await _query.QueryAsync(new TabHistoryQueryRequest
        {
            TabLegacyId = "smith",
            StartInclusiveUtc = decemberStart,
            EndExclusiveUtc = januaryStart,
            Skip = 0,
            Take = 50,
        });

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("December", Assert.Single(page.Rows).Note);
    }

    [Fact]
    public async Task Query_MissingOrDeletedTab_IsEmpty()
    {
        InsertEntry("smith", Utc(2026, 12, 18, 10), "Drink", 6m, "GN");
        using (var db = _factory.OpenConnection())
        {
            db.Execute("UPDATE Tabs SET IsDeleted = 1 WHERE LegacyId = 'smith'");
        }

        var deleted = await _query.QueryAsync(new TabHistoryQueryRequest { TabLegacyId = "smith" });
        Assert.Equal(0, deleted.TotalCount);
        Assert.Empty(deleted.Rows);

        var missing = await _query.QueryAsync(new TabHistoryQueryRequest { TabLegacyId = "nobody" });
        Assert.Equal(0, missing.TotalCount);
        Assert.Empty(missing.Rows);
    }

    private void SeedTab(string legacyId)
    {
        using var db = _factory.OpenConnection();
        db.Execute(
            """
            INSERT INTO Tabs (LegacyId, Name, DisplayName, Balance, IsMember, IsGuest, TabType, IsArchived, CreatedAt, UpdatedAt)
            VALUES (@legacyId, @legacyId, @legacyId, 0, 1, 0, 'Member', 0, datetime('now'), datetime('now'))
            """,
            new { legacyId });
    }

    private void InsertEntry(string tabLegacyId, DateTimeOffset occurredAt, string entryType, decimal amount, string note)
    {
        using var db = _factory.OpenConnection();
        var stamp = occurredAt.UtcDateTime.ToString("O");
        db.Execute(
            """
            INSERT INTO TabEntries (TabId, EntryType, Amount, Note, OccurredAt, CreatedAt)
            SELECT Id, @entryType, @amount, @note, @stamp, @stamp
            FROM Tabs WHERE LegacyId = @tabLegacyId
            """,
            new { tabLegacyId, entryType, amount, note, stamp });
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, TimeSpan.Zero);
}

public sealed class TabHistoryLoadRulesTests
{
    [Fact]
    public void DefaultPreset_IsThisMonth()
    {
        Assert.Equal(TabHistoryRangePreset.ThisMonth, TabHistoryLoadRules.DefaultPreset);
        Assert.Equal(150, TabHistoryLoadRules.PageSize);
    }

    [Fact]
    public void FormatStatus_Empty_TellsStaffToPickAnotherRange()
    {
        Assert.Equal(
            "No lines for this tab in “This month”.",
            TabHistoryLoadRules.FormatStatus(0, 0, "This month"));
    }

    [Fact]
    public void FormatStatus_PartialPage_OffersLoadOlder()
    {
        var text = TabHistoryLoadRules.FormatStatus(150, 842, "All time");
        Assert.Contains("Showing 150 of 842", text, StringComparison.Ordinal);
        Assert.Contains("Load older", text, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatStatus_CompletePage_OmitsLoadOlder()
    {
        var text = TabHistoryLoadRules.FormatStatus(12, 12, "December 2026 (this month)");
        Assert.StartsWith("12 line(s) — December 2026 (this month).", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Load older", text, StringComparison.Ordinal);
    }
}
