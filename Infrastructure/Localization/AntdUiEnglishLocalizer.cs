namespace DSTVER.Infrastructure.Localization;

/// <summary>
/// Supplies English text for AntdUI-owned surfaces. AntdUI otherwise falls back to its
/// built-in Chinese strings even when the process UI culture is English.
/// </summary>
internal sealed class AntdUiEnglishLocalizer : AntdUI.ILocalization
{
    internal static AntdUiEnglishLocalizer Instance { get; } = new();

    private AntdUiEnglishLocalizer()
    {
    }

    internal static void Configure()
    {
        AntdUI.Localization.SetLanguage("en-US");
        AntdUI.Localization.Provider = Instance;
    }

    public string GetLocalizedString(string key)
    {
        return key switch
        {
            "ID" => "en-US",
            "Cancel" => "Cancel",
            "OK" => "OK",
            "Now" => "Now",
            "ToDay" => "Today",
            "NoData" => "No data",
            "Undo" => "Undo",
            "Redo" => "Redo",
            "Cut" => "Cut",
            "Copy" => "Copy",
            "Paste" => "Paste",
            "Delete" => "Delete",
            "SelectAll" => "Select All",
            "YearFormat" => "yyyy",
            "MonthFormat" => "MMM",
            "Mon" => "Mon",
            "Tue" => "Tue",
            "Wed" => "Wed",
            "Thu" => "Thu",
            "Fri" => "Fri",
            "Sat" => "Sat",
            "Sun" => "Sun",
            "ItemsPerPage" => "Per page",
            "Filter" => "Filter",
            "Filter.Clean" => "Clear",
            "Filter.SelectAll" => "(Select All)",
            "Filter.Blank" => "(Blank)",
            "Filter.Search" => "Search",
            "Filter.Equal" => "Equals",
            "Filter.NotEqual" => "Does not equal",
            "Filter.Greater" => "Greater than",
            "Filter.Less" => "Less than",
            "Filter.Contain" => "Contains",
            "Filter.NotContain" => "Does not contain",
            "Filter.None" => "None",
            "Table.Summary.SUM" => "SUM",
            "Table.Summary.AVG" => "AVG",
            "Table.Summary.MIN" => "MIN",
            "Table.Summary.MAX" => "MAX",
            "Table.Summary.COUNT" => "COUNT",
            "Table.Summary.NONE" => "None",
            "Loading" => "LOADING",
            "Processing" => "Processing",
            "Loading2" => "Loading in progress...",
            "PleaseWait" => "Please wait",
            "smileys emotion" => "Smileys & Emotion",
            "people body" => "People & Body",
            "animals nature" => "Animals & Nature",
            "food drink" => "Food & Drink",
            "travel places" => "Travel & Places",
            "activities" => "Activities",
            "objects" => "Objects",
            "symbols" => "Symbols",
            "flags" => "Flags",
            // A null result tells AntdUI to retain a control's application-owned text.
            _ => null!
        };
    }
}
