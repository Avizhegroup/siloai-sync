using SiloAI.Application.Shared;
using Telerik.Blazor;

namespace SiloAI.UI.Pages;

public partial class RetrievalGate
{
    private record class WorkspaceOption(int Id, string Name);

    /// <summary>The dropdown's value for the default row (no workspace).</summary>
    private const int DefaultRow = 0;

    private bool _isBusy;
    private int _workspaceId = DefaultRow;
    private bool _isEnabled;
    private double _threshold = RetrievalGateRules.DefaultThreshold;
    private string? _scope;
    private List<WorkspaceOption> _workspaces = [new(DefaultRow, "پیش‌فرض (همه فضاهای کار)")];
    private List<RetrievalGateSettingDto> _settings = [];
    private RetrievalGateReportDto _report = new();

    [Inject] public AiApiClient ApiClient { get; set; } = default!;

    [CascadingParameter] public TelerikNotification Notification { get; set; } = default!;
    [CascadingParameter] public DialogFactory Dialog { get; set; } = default!;

    protected override Task OnInitializedAsync() => LoadAsync();

    private async Task LoadAsync()
    {
        _isBusy = true;

        try
        {
            var workspaces = await ApiClient.GetFromJsonAsync<List<WorkspaceDto>>("admin/workspaces") ?? [];

            _workspaces = [new(DefaultRow, "پیش‌فرض (همه فضاهای کار)"), .. workspaces.Select(w => new WorkspaceOption(w.Id, w.Name))];
            _settings = await ApiClient.GetFromJsonAsync<List<RetrievalGateSettingDto>>("admin/retrieval-gate/settings") ?? [];
            _report = await ApiClient.GetFromJsonAsync<RetrievalGateReportDto>("admin/retrieval-gate/report?days=30") ?? new();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private void Edit(RetrievalGateSettingDto row)
    {
        _workspaceId = row.WorkspaceId ?? DefaultRow;
        _isEnabled = row.IsEnabled;
        _threshold = row.SkipThreshold;
        _scope = row.KnowledgeScope;
    }

    private void ResetForm()
    {
        _workspaceId = DefaultRow;
        _isEnabled = false;
        _threshold = RetrievalGateRules.DefaultThreshold;
        _scope = null;
    }

    private async Task SaveAsync()
    {
        var invalid = RetrievalGateRules.Validate(_threshold, _scope);

        if (invalid is not null)
        {
            Notification.Show(invalid, "warning");
            return;
        }

        var command = new SaveRetrievalGateSettingCommand
        {
            WorkspaceId = _workspaceId == DefaultRow ? null : _workspaceId,
            IsEnabled = _isEnabled,
            SkipThreshold = _threshold,
            KnowledgeScope = _scope
        };

        await ChangeAsync(() => ApiClient.PutAsJsonAsync("admin/retrieval-gate/settings", command), "تنظیم ذخیره شد.");
    }

    private async Task DeleteAsync(RetrievalGateSettingDto row)
    {
        if (await Dialog.ConfirmAsync("این تنظیم حذف شود؟", "توجه", "حذف", "انصراف"))
            await ChangeAsync(() => ApiClient.DeleteAsync($"admin/retrieval-gate/settings/{row.Id}"), "تنظیم حذف شد.");
    }

    private async Task ChangeAsync(Func<Task<HttpResponseMessage>> call, string success)
    {
        _isBusy = true;

        try
        {
            var response = await call();

            if (response.IsSuccessStatusCode)
                Notification.Show(success, "success");
            else
                Notification.Show(ApiErrorMessage.Extract((int)response.StatusCode, await response.Content.ReadAsStringAsync()), "error");

            await LoadAsync();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isBusy = false;
        }
    }

    private static string OutcomeText(int outcome) => outcome switch
    {
        1 => "جستجو شد",
        2 => "بدون جستجو",
        _ => "خطا؛ جستجو شد"
    };
}
