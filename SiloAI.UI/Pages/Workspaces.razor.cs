using Microsoft.AspNetCore.Components.Web;

namespace SiloAI.UI.Pages;

public partial class Workspaces
{
    public bool IsLoading;

    public List<CustomerDto>? _customers;
    public List<WorkspaceDto>? _workspaces;

    /// <summary>Opens the page on one customer, for example from the customers page (/workspaces?customerId=3).</summary>
    [SupplyParameterFromQuery(Name = "customerId")]
    public int? InitialCustomerId { get; set; }

    public int? _customerId;
    public string _status = string.Empty;
    public string _search = string.Empty;

    private sealed record StatusOption(string Value, string Text);

    private static readonly List<StatusOption> _statusOptions =
    [
        new(string.Empty, "همه"),
        new(WorkspaceStatus.Active, "فعال"),
        new(WorkspaceStatus.Suspended, "معلق")
    ];

    // Create / edit dialog
    public bool _showForm;
    public bool _isEditing;
    public string _formExternalId = string.Empty;
    public string _formName = string.Empty;
    public int? _formMaxDocuments;
    public int? _formMaxStorageMb;
    public int? _formMaxRequests;

    // Customer defaults
    public int? _defaultMaxDocuments;
    public int? _defaultMaxStorageMb;
    public int? _defaultMaxRequests;

    // Delete dialog
    public bool _showDelete;
    public WorkspaceDto? _deleteTarget;
    public string _deleteConfirm = string.Empty;

    // Usage dialog
    public bool _showDetails;
    public WorkspaceDto? _detailsTarget;
    public List<WorkspaceUsageRowDto>? _usageByFeature;
    public List<WorkspaceUsageRowDto>? _usageByDay;

    [Inject] public AiApiClient ApiClient { get; set; }

    [CascadingParameter] public TelerikNotification Notification { get; set; }

    protected override async Task OnInitializedAsync()
    {
        _customers = await ApiClient.GetFromJsonAsync<List<CustomerDto>>("admin/customers") ?? [];

        var initial = InitialCustomerId is { } id && _customers.Any(c => c.Id == id)
            ? id
            : _customers.FirstOrDefault()?.Id;

        await OnCustomerChanged(initial);
    }

    private async Task OnCustomerChanged(int? customerId)
    {
        _customerId = customerId;
        _workspaces = null;

        var customer = _customers?.FirstOrDefault(c => c.Id == customerId);
        _defaultMaxDocuments = customer?.DefaultMaxDocumentsPerWorkspace;
        _defaultMaxStorageMb = customer?.DefaultMaxStorageMbPerWorkspace;
        _defaultMaxRequests = customer?.DefaultMaxRequestsPerWorkspacePerDay;

        if (customerId is not null)
            await LoadWorkspaces();
    }

    private async Task OnSearchKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
            await LoadWorkspaces();
    }

    private async Task LoadWorkspaces()
    {
        if (_customerId is not { } customerId)
            return;

        IsLoading = true;

        try
        {
            var query = $"admin/customers/{customerId}/workspaces?status={Uri.EscapeDataString(_status ?? string.Empty)}"
                        + $"&search={Uri.EscapeDataString(_search ?? string.Empty)}";

            _workspaces = await ApiClient.GetFromJsonAsync<List<WorkspaceDto>>(query) ?? [];
        }
        catch (Exception ex)
        {
            Notification.Show($"بارگذاری فضاهای کاری ناموفق بود: {ex.Message}", "error");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string ToMb(long bytes) => (bytes / 1024d / 1024d).ToString("0.##");

    private void OpenCreate()
    {
        _isEditing = false;
        _formExternalId = string.Empty;
        _formName = string.Empty;
        _formMaxDocuments = null;
        _formMaxStorageMb = null;
        _formMaxRequests = null;
        _showForm = true;
    }

    private void OpenEdit(WorkspaceDto workspace)
    {
        _isEditing = true;
        _formExternalId = workspace.ExternalId;
        _formName = workspace.Name;
        _formMaxDocuments = workspace.MaxDocuments;
        _formMaxStorageMb = workspace.MaxStorageMb;
        _formMaxRequests = workspace.MaxRequestsPerDay;
        _showForm = true;
    }

    private async Task SaveWorkspace()
    {
        if (_customerId is not { } customerId)
            return;

        var error = WorkspaceExternalId.Validate(_formExternalId);
        if (!_isEditing && error is not null)
        {
            Notification.Show(error, "error");
            return;
        }

        IsLoading = true;

        try
        {
            HttpResponseMessage response;

            if (_isEditing)
            {
                response = await ApiClient.PutAsJsonAsync(
                    $"admin/customers/{customerId}/workspaces/{Uri.EscapeDataString(_formExternalId)}",
                    new UpdateWorkspaceRequest
                    {
                        Name = _formName,
                        MaxDocuments = _formMaxDocuments,
                        MaxStorageMb = _formMaxStorageMb,
                        MaxRequestsPerDay = _formMaxRequests
                    });
            }
            else
            {
                response = await ApiClient.PostAsJsonAsync(
                    $"admin/customers/{customerId}/workspaces",
                    new CreateWorkspaceRequest
                    {
                        ExternalId = _formExternalId,
                        Name = _formName,
                        MaxDocuments = _formMaxDocuments,
                        MaxStorageMb = _formMaxStorageMb,
                        MaxRequestsPerDay = _formMaxRequests
                    });
            }

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(await ReadErrorAsync(response), "error");
                return;
            }

            _showForm = false;
            await LoadWorkspaces();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ToggleSuspend(WorkspaceDto workspace)
    {
        if (_customerId is not { } customerId)
            return;

        IsLoading = true;

        try
        {
            var action = workspace.Status == WorkspaceStatus.Suspended ? "resume" : "suspend";

            var response = await ApiClient.PostAsJsonAsync(
                $"admin/customers/{customerId}/workspaces/{Uri.EscapeDataString(workspace.ExternalId)}/{action}",
                new { });

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(await ReadErrorAsync(response), "error");
                return;
            }

            await LoadWorkspaces();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OpenDelete(WorkspaceDto workspace)
    {
        _deleteTarget = workspace;
        _deleteConfirm = string.Empty;
        _showDelete = true;
    }

    private async Task ConfirmDelete()
    {
        if (_customerId is not { } customerId || _deleteTarget is null)
            return;

        IsLoading = true;

        try
        {
            var response = await ApiClient.DeleteAsync(
                $"admin/customers/{customerId}/workspaces/{Uri.EscapeDataString(_deleteTarget.ExternalId)}");

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(await ReadErrorAsync(response), "error");
                return;
            }

            // The admin may have been working inside the workspace that was just deleted.
            if (ApiClient.WorkspaceId == _deleteTarget.Id)
                ApiClient.WorkspaceId = null;

            _showDelete = false;
            _deleteTarget = null;
            await LoadWorkspaces();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task OpenDetails(WorkspaceDto workspace)
    {
        if (_customerId is not { } customerId)
            return;

        _detailsTarget = workspace;
        _usageByFeature = null;
        _usageByDay = null;
        _showDetails = true;

        var from = DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd");
        var baseUrl = $"admin/customers/{customerId}/workspace-usage?workspaceId={workspace.Id}&from={from}";

        try
        {
            _usageByFeature = await ApiClient.GetFromJsonAsync<List<WorkspaceUsageRowDto>>($"{baseUrl}&groupBy=feature");
            _usageByDay = await ApiClient.GetFromJsonAsync<List<WorkspaceUsageRowDto>>($"{baseUrl}&groupBy=day");
        }
        catch (Exception ex)
        {
            Notification.Show($"بارگذاری مصرف ناموفق بود: {ex.Message}", "error");
        }
    }

    private async Task SaveDefaults()
    {
        if (_customerId is not { } customerId)
            return;

        IsLoading = true;

        try
        {
            var response = await ApiClient.PutAsJsonAsync(
                $"admin/customers/{customerId}/workspace-defaults",
                new UpdateCustomerWorkspaceDefaultsCommand
                {
                    DefaultMaxDocumentsPerWorkspace = _defaultMaxDocuments,
                    DefaultMaxStorageMbPerWorkspace = _defaultMaxStorageMb,
                    DefaultMaxRequestsPerWorkspacePerDay = _defaultMaxRequests
                });

            if (!response.IsSuccessStatusCode)
            {
                Notification.Show(await ReadErrorAsync(response), "error");
                return;
            }

            var customer = _customers?.FirstOrDefault(c => c.Id == customerId);
            if (customer is not null)
            {
                customer.DefaultMaxDocumentsPerWorkspace = _defaultMaxDocuments;
                customer.DefaultMaxStorageMbPerWorkspace = _defaultMaxStorageMb;
                customer.DefaultMaxRequestsPerWorkspacePerDay = _defaultMaxRequests;
            }

            Notification.Show("پیش‌فرض‌ها ذخیره شد.", "success");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync();
            using var doc = System.Text.Json.JsonDocument.Parse(body);

            if (doc.RootElement.TryGetProperty("message", out var message))
                return message.GetString() ?? body;
        }
        catch
        {
            // Not JSON: fall through to the status text.
        }

        return $"خطا ({(int)response.StatusCode}): {response.ReasonPhrase}";
    }
}
