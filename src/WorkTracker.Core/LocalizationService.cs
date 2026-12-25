using System.ComponentModel;
using System.Text.Json;

namespace WorkTracker.Core.Services;

/// <summary>
/// Centralized localization. Bound from XAML via {x:Bind Loc['key'], Mode=OneWay}.
/// Raising PropertyChanged("Item") refreshes every string in the UI without restart.
/// CRITICAL: this never touches user-entered data (task/category/project/remarks).
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    private Dictionary<string, string> _strings = new();
    public string Language { get; private set; } = "ja-JP";
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public string this[string key] => _strings.TryGetValue(key, out var v) ? v : key;

    public string AppTitle => this["app_title"];

    public string File => this["file"];
    public string ExportCsv => this["export_csv"];
    public string Backup => this["backup"];
    public string Restore => this["restore"];
    public string ManageProjects => this["manage_projects"];
    public string Settings => this["settings"];
    public string Mini => this["mini"];
    public string Exit => this["exit"];
    public string Category => this["category"];
    public string CatProject => this["cat_project"];
    public string Delete => this["delete"];
    public string History => this["history"];
    public string Graph => this["graph"];
    public string Help => this["help"];
    public string About => this["about"];
    public string LangEn => this["lang_en"];
    public string LangJa => this["lang_ja"];
    public string TodaysTotal => this["todays_total"];
    public string ColCategory => this["col_category"];
    public string PhTask => this["ph_task"];
    public string ColProject => this["col_project"];
    public string PhRemarks => this["ph_remarks"];
    public string ColTask => this["col_task"];
    public string ColPlanned => this["col_planned"];
    public string ColElapsed => this["col_elapsed"];
    public string ColRemarks => this["col_remarks"];
    public string ColAction => this["col_action"];
    public string AddTask => this["add_task"];
    public string Today => this["today"];
    public string ThisWeek => this["this_week"];
    public string ThisMonth => this["this_month"];
    public string Search => this["search"];
    public string AddEntry => this["add_entry"];
    public string Edit => this["edit"];
    public string OkDelete => this["ok_delete"];
    public string Date => this["date"];
    public string StartTime => this["start_time"];
    public string EndTime => this["end_time"];
    public string Actual => this["actual"];
    public string Close => this["close"];
    public string ThemeToggle => this["theme_toggle"];
    public string ChartDaily => this["chart_daily"];
    public string ChartCategory => this["chart_category"];
    public string ChartPva => this["chart_pva"];
    public string ChartProject => this["chart_project"];
    public string NoData => this["no_data"];
    public string From => this["from"];
    public string To => this["to"];
    public string EditTask => this["edit_task"];
    public string ResetTask => this["reset_task"];
    public string ResetAll => this["reset_all"];
    public string ManageCatProj => this["manage_cat_proj"];
    public string ViewCumulative => this["view_cumulative"];
    public string ViewDaily => this["view_daily"];
    public string TodayBtn => this["today_btn"];
    public string PrevDay => this["prev_day"];
    public string NextDay => this["next_day"];
    public string DayTotal => this["day_total"];
    public string WeekTotal => this["week_total"];
    public string EditElapsedHint => this["edit_elapsed_hint"];
    public string PickDate => this["pick_date"];

    public void Load(string language, Action<string, string> persist)
    {
        var file = language.StartsWith("ja") ? "strings.ja.json" : "strings.en.json";
        var path = Path.Combine(AppContext.BaseDirectory, "Resources", file);
        if (System.IO.File.Exists(path))
        {
            _strings = JsonSerializer.Deserialize<Dictionary<string, string>>(System.IO.File.ReadAllText(path)) ?? new();
        }
        Language = language.StartsWith("ja") ? "ja-JP" : "en-US";
        persist("language", Language);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
        LanguageChanged?.Invoke();
    }

    public void Toggle() => Load(Language == "ja-JP" ? "en-US" : "ja-JP", (_, _) => { });
}
