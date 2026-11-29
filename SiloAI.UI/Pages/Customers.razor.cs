using SiloAI.Domains;

namespace SiloAI.UI.Pages;

public partial class Customers
{
    public bool IsLoading;
    public string _newName = string.Empty;
    public decimal _newCredit = 0;
    public decimal _newMultiplier = CustomerPricingDefaults.Multiplier;
    public bool _newStopOnInsufficientCredit = true;
    public int? _editingId;
    public bool _showCreate;
    public bool _showEdit;
    public string _editName = string.Empty;
    public decimal _editMultiplier;
    public bool _editStopOnInsufficientCredit = true;
    public bool _showApiKeys;
    public string _newKeyLabel = string.Empty;
    public DateTime _newKeyExpiresAt = DateTime.Today.AddYears(1);
    public string? _newKeyValue;
    public bool _isKeyLoading;

    // Platform keys (workspaces): the kind of key to create and its options.
    public enum KeyMode { Simple, RuntimeCustomerWide, RuntimeBound, Management }

    public sealed record KeyModeOption(KeyMode Mode, string Text);

    public static readonly List<KeyModeOption> _keyModes =
    [
        new(KeyMode.Simple, "ساده — داده‌های سراسری (مثل قبل)"),
        new(KeyMode.RuntimeCustomerWide, "پلتفرم — اجرایی، همه‌ی فضاهای کاری"),
        new(KeyMode.RuntimeBound, "پلتفرم — اجرایی، یک فضای کاری"),
        new(KeyMode.Management, "پلتفرم — مدیریتی")
    ];

    public KeyMode _newKeyMode = KeyMode.Simple;
    public string _newKeyWorkspaceExternalId = string.Empty;
    public bool _newKeyAutoCreate;
    public int? _newKeyRateLimit;
    public bool _lastCreatedCustomerWide;

    [Inject] public NavigationManager Navigation { get; set; }

    private static string KeyModeHint(KeyMode mode) => mode switch
    {
        KeyMode.RuntimeCustomerWide => "برای بک‌اند پلتفرم: هر درخواست با هدر X-Workspace-Id مشخص می‌کند برای کدام کاربر است.",
        KeyMode.RuntimeBound => "کلیدی که فقط به یک فضای کاری دسترسی دارد.",
        KeyMode.Management => "فقط برای بک‌اند پلتفرم: ساخت/تعلیق/حذف فضای کاری و صدور کلید اجرایی. برای گفتگو و اسناد کار نمی‌کند.",
        _ => "کلید قدیمی: روی داده‌های سراسری کار می‌کند و تغییری نکرده است."
    };

    public List<CustomerDto>? _customers;
    public List<ApiKeyDto>? _customerKeys;
    public CustomerDto? _selectedCustomer;


    [Inject] public AiApiClient ApiClient { get; set; }

    [CascadingParameter] public TelerikNotification Notification { get; set; }

    protected override async Task OnInitializedAsync()
    {
        await LoadCustomers();
    }

    private async Task LoadCustomers()
    {
        IsLoading = true;
       
        _customers = await ApiClient.GetFromJsonAsync<List<CustomerDto>>("admin/customers");
        
        IsLoading = false;     
    }

    private void OpenCreate()
    {
        _newName = string.Empty;
        _newCredit = 0;
        _newMultiplier = CustomerPricingDefaults.Multiplier;
        _newStopOnInsufficientCredit = true;
        _showCreate = true;
    }

    private async Task CreateCustomer()
    {
        if (string.IsNullOrWhiteSpace(_newName))
        {
            Notification.Show("نام مشتری الزامی است.", "error");

            return;
        }

        IsLoading = true;
        
        var response = await ApiClient.PostAsJsonAsync("admin/customers", new CreateCustomerRequest
           {
              Name = _newName,
              InitialCreditToman = _newCredit,
              Multiplier = _newMultiplier,
              StopOnInsufficientCredit = _newStopOnInsufficientCredit
           });

         response.EnsureSuccessStatusCode();

        _newName = string.Empty;

        _newCredit = 0;

        _newMultiplier = CustomerPricingDefaults.Multiplier;

        _newStopOnInsufficientCredit = true;

        _showCreate = false;

        await LoadCustomers();
       
       IsLoading = false;
    }

    private void StartEdit(CustomerDto customer)
    {
        _editingId = customer.Id;

        _editName = customer.Name;

        _editMultiplier = customer.Multiplier;



        _editStopOnInsufficientCredit = customer.StopOnInsufficientCredit;

        _showEdit = true;
    }

    private void CancelEdit()
    {
        _editingId = null;

        _showEdit = false;
    }

    private async Task SaveEdit()
    {
        if (_editingId is not { } id) return;

        IsLoading = true;
         
        var response = await ApiClient.PutAsJsonAsync($"admin/customers/{id}", new UpdateCustomerRequest
           {
               Name = _editName,
               Multiplier = _editMultiplier,
               StopOnInsufficientCredit = _editStopOnInsufficientCredit
           });

        response.EnsureSuccessStatusCode();

        _editingId = null;

        _showEdit = false;

        await LoadCustomers();
       
         IsLoading = false;
    }

    private async Task DeleteCustomer(int id)
    {
        IsLoading = true;
      
        var response = await ApiClient.DeleteAsync($"admin/customers/{id}");

        response.EnsureSuccessStatusCode();
       
        await LoadCustomers();
       
        IsLoading = false;
    }

    private async Task ShowApiKeys(CustomerDto customer)
    {
        _selectedCustomer = customer;

        _showApiKeys = true;

        _newKeyValue = null;

        await LoadCustomerApiKeys(customer.Id);
    }

    private async Task LoadCustomerApiKeys(int customerId)
    {
        _isKeyLoading = true;
     
       _customerKeys = await ApiClient.GetFromJsonAsync<List<ApiKeyDto>>($"admin/customers/{customerId}/platform-keys");
       
       _isKeyLoading = false;
       
    }

    private async Task CreateApiKey()
    {
       if (string.IsNullOrWhiteSpace(_newKeyLabel))
        {
             Notification.Show("عنوان کلید الزامی است.", "error");

             return;
        }

       _isKeyLoading = true;

       _newKeyValue = null;
       
       HttpResponseMessage response;

       if (_newKeyMode == KeyMode.Simple)
       {
           response = await ApiClient.PostAsJsonAsync("admin/api-keys", new CreateApiKeyRequest
           {
               Label = _newKeyLabel,
               ExpiresAt = _newKeyExpiresAt.ToUniversalTime(),
               CustomerId = _selectedCustomer!.Id
           });
       }
       else
       {
           response = await ApiClient.PostAsJsonAsync($"admin/customers/{_selectedCustomer!.Id}/platform-keys", new CreatePlatformKeyRequest
           {
               CustomerId = _selectedCustomer.Id,
               Kind = _newKeyMode == KeyMode.Management ? ApiKeyKind.Management : ApiKeyKind.Runtime,
               Label = _newKeyLabel,
               ExpiresAt = _newKeyExpiresAt.ToUniversalTime(),
               Scope = _newKeyMode == KeyMode.RuntimeBound ? ApiKeyScope.WorkspaceBound : ApiKeyScope.CustomerWide,
               WorkspaceExternalId = _newKeyMode == KeyMode.RuntimeBound ? _newKeyWorkspaceExternalId : null,
               AutoCreateWorkspaces = _newKeyMode == KeyMode.RuntimeCustomerWide && _newKeyAutoCreate,
               RateLimitPerMinute = _newKeyRateLimit
           });
       }

       if (!response.IsSuccessStatusCode)
       {
           Notification.Show(await ReadKeyErrorAsync(response), "error");
           _isKeyLoading = false;

           return;
       }

       _lastCreatedCustomerWide = _newKeyMode == KeyMode.RuntimeCustomerWide;

       var created = await response.Content.ReadFromJsonAsync<ApiKeyDto>();

       _newKeyValue = created?.KeyValue;

       _newKeyLabel = string.Empty;

       _newKeyExpiresAt = DateTime.Today.AddYears(1);

       _newKeyWorkspaceExternalId = string.Empty;

       _newKeyAutoCreate = false;

       _newKeyRateLimit = null;

       await LoadCustomerApiKeys(_selectedCustomer.Id);
     
      _isKeyLoading = false;
    }

    private static async Task<string> ReadKeyErrorAsync(HttpResponseMessage response)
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

    private async Task RevokeApiKey(int keyId)
    {
        _isKeyLoading = true;
      
        var response = await ApiClient.DeleteAsync($"admin/api-keys/{keyId}");

        response.EnsureSuccessStatusCode();

        await LoadCustomerApiKeys(_selectedCustomer!.Id);
      
       _isKeyLoading = false;
    }
}
