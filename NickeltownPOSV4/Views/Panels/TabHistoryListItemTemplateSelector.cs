using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NickeltownPOSV4.ViewModels;

namespace NickeltownPOSV4.Views.Panels;

public sealed class TabHistoryListItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? MonthHeaderTemplate { get; set; }

    public DataTemplate? EntryTemplate { get; set; }

    protected override DataTemplate SelectTemplateCore(object item) =>
        item is TabHistoryMonthHeaderItem ? MonthHeaderTemplate! : EntryTemplate!;

    protected override DataTemplate SelectTemplateCore(object item, DependencyObject container) =>
        SelectTemplateCore(item);
}
