using UnattendLocal.Core;

namespace UnattendLocal.Desktop;

// A pending query must never expose an old selection for navigation.
public sealed class SettingsSearchSession
{
    private readonly IReadOnlyList<SettingSearchResult> rows;
    private bool configuredOnly, changedOnly;

    public SettingsSearchSession() => rows = SettingsSearchCatalog.All;

    // The owner is disabled during modal search. Snapshot once, without retaining
    // the plan or indexing user-entered data on every keystroke.
    public SettingsSearchSession(InstallPlan plan, GeneratorService service) =>
        rows = SearchSetting.Snapshot(plan, service);

    public string Query { get; private set; } = "";
    public int? PageIndex { get; private set; }
    public bool IsPending { get; private set; }
    public IReadOnlyList<SettingSearchResult> Results { get; private set; } = [];
    public SettingSearchResult? Selected { get; private set; }

    public void Request(string? query, int? pageIndex, bool configuredOnly = false, bool changedOnly = false)
    {
        Query = query ?? "";
        this.configuredOnly = configuredOnly;
        this.changedOnly = changedOnly;
        PageIndex = SettingsSearchCatalog.NormalizeCategory(pageIndex);
        IsPending = true;
        Selected = null;
    }

    public void Refresh()
    {
        if (!IsPending) return;
        Results = SettingsSearchCatalog.Search(rows, Query, PageIndex, configuredOnly, changedOnly);
        Selected = Results.FirstOrDefault();
        IsPending = false;
    }

    public void Select(SettingSearchResult? result) => Selected = !IsPending && result != null && Results.Contains(result) ? result : null;
}
