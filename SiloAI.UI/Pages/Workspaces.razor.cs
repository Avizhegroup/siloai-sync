using SiloAI.Application.Shared;
using System.Net;
using Telerik.Blazor;

namespace SiloAI.UI.Pages;

public partial class Workspaces
{
    public bool IsLoading = true;
    public bool IsSaving;
    public int? EditingId;
    public string Name = string.Empty;
    public string? Description = string.Empty;
    public List<WorkspaceDto>? WorkspaceList;

    [Inject] public AiApiClient ApiClient { get; set; } = default!;

    [CascadingParameter] public TelerikNotification Notification { get; set; } = default!;
    [CascadingParameter] public DialogFactory Dialog { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        IsLoading = true;

        try
        {
            WorkspaceList = await ApiClient.GetFromJsonAsync<List<WorkspaceDto>>("admin/workspaces") ?? new List<WorkspaceDto>();
        }
        catch (HttpRequestException ex)
        {
            WorkspaceList ??= new List<WorkspaceDto>();

            Notification.Show(ApiErrorMessage.Extract(ex.StatusCode is { } code ? (int)code : 500, null), "error");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void StartEdit(WorkspaceDto workspace)
    {
        EditingId = workspace.Id;
        Name = workspace.Name;
        Description = workspace.Description ?? string.Empty;
    }

    private void ResetForm()
    {
        EditingId = null;
        Name = string.Empty;
        Description = string.Empty;
    }

    private async Task SaveAsync()
    {
        var invalid = WorkspaceRules.Validate(Name, Description);

        if (invalid is not null)
        {
            Notification.Show(invalid, "warning");
            return;
        }

        IsSaving = true;

        try
        {
            var wasEditing = EditingId is not null;

            HttpResponseMessage response = EditingId is null
                ? await ApiClient.PostAsJsonAsync("admin/workspaces", new CreateWorkspaceCommand { Name = Name.Trim(), Description = Description })
                : await ApiClient.PutAsJsonAsync($"admin/workspaces/{EditingId}", new UpdateWorkspaceCommand { Name = Name.Trim(), Description = Description });

            if (!response.IsSuccessStatusCode)
            {
                await ShowFailureAsync(response);

                // The workspace is gone (deleted elsewhere): leave edit mode and show what is left.
                if (response.StatusCode == HttpStatusCode.NotFound && wasEditing)
                {
                    ResetForm();

                    await LoadAsync();
                }

                return;
            }

            Notification.Show(wasEditing ? "فضای کار با موفقیت به‌روزرسانی شد." : "فضای کار با موفقیت ثبت شد.", "success");

            ResetForm();

            await LoadAsync();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task DeleteAsync(WorkspaceDto workspace)
    {
        var confirmed = await Dialog.ConfirmAsync(
            $"آیا از حذف فضای کار «{workspace.Name}» اطمینان دارید؟",
            "توجه",
            "حذف",
            "انصراف");

        if (!confirmed)
        {
            return;
        }

        IsSaving = true;

        try
        {
            var response = await ApiClient.DeleteAsync($"admin/workspaces/{workspace.Id}");

            if (!response.IsSuccessStatusCode)
            {
                await ShowFailureAsync(response);
            }
            else
            {
                Notification.Show("فضای کار حذف شد.", "success");

                if (EditingId == workspace.Id)
                {
                    ResetForm();
                }
            }

            await LoadAsync();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task ShowFailureAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();

        Notification.Show(ApiErrorMessage.Extract((int)response.StatusCode, body), "error");
    }
}
