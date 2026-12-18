namespace NickeltownPOSV4.ViewModels;

/// <summary>One virtualized History list row — month header or ledger line.</summary>
public abstract class TabHistoryListItem
{
}

public sealed class TabHistoryMonthHeaderItem : TabHistoryListItem
{
    public TabHistoryMonthHeaderItem(TabHistoryMonthGroupViewModel group) => Group = group;

    public TabHistoryMonthGroupViewModel Group { get; }
}

public sealed class TabHistoryEntryListItem : TabHistoryListItem
{
    public TabHistoryEntryListItem(TabHistoryEntryItemViewModel entry) => Entry = entry;

    public TabHistoryEntryItemViewModel Entry { get; }
}
