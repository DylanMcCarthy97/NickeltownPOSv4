using NickeltownPOSV4.Data.Sqlite;

namespace NickeltownPOSV4.ViewModels;

/// <summary>Paging and copy for the tab History slide panel.</summary>
public static class TabHistoryLoadRules
{
    public const int PageSize = SqliteTabHistoryQuery.DefaultPageSize;

    public static TabHistoryRangePreset DefaultPreset => TabHistoryRangePreset.ThisMonth;

    public static string FormatStatus(int shownCount, int totalCount, string rangeSummary)
    {
        if (shownCount <= 0 || totalCount <= 0)
        {
            return $"No lines for this tab in “{rangeSummary}”.";
        }

        if (shownCount < totalCount)
        {
            return
                $"Showing {shownCount} of {totalCount} line(s) — {rangeSummary}. " +
                "Tap Load older for more. Check entries and tap Export selected to PDF.";
        }

        var monthBit = shownCount == 1 ? "1 line" : $"{shownCount} line(s)";
        return $"{monthBit} — {rangeSummary}. Check entries (or a month) and tap Export selected to PDF.";
    }
}
