using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using SiloAI.Application.Shared;
using System.Net;
using SiloAI.UI.Components;
using Telerik.Blazor;

namespace SiloAI.UI.Pages;

public partial class RagInstructions
{
    public bool IsLoading = true;
    public bool IsSaving;
    public Guid? EditingId;
    public List<RagInstructionDto>? Instructions;
    public RagInstructionDto Request = NewModel();
    public const long MaxUploadSize = 5 * 1024 * 1024;

    public List<RagDocTypeItem> DocTypes { get; } =
[
    new()
    {
        Code = RagDocType.GeneralChat,
        Title = "گفتگوی عمومی"
    },
    new()
    {
        Code = RagDocType.Report,
        Title = "گزارش"
    },
    new()
    {
        Code = RagDocType.ImageOCR,
        Title = "تصویر"
    },
    new()
    {
        Code = RagDocType.PageAgent,
        Title = "عامل صفحه محور"
    },
    new()
    {
        Code = RagDocType.Support,
        Title = "پشتیبان"
    },
    new()
    {
        Code = RagDocType.ImageGeneration,
        Title = "تولید تصویر"
    },
    new()
    {
        Code = RagDocType.ImageAnalysis,
        Title = "تحلیل تصویر"
    }
];

    [Inject] public AiApiClient ApiClient { get; set; } = default!;

    [Inject] public IJSRuntime Js { get; set; } = default!;

    [CascadingParameter] public TelerikNotification Notification { get; set; } = default!;
    [CascadingParameter] public DialogFactory Dialog { get; set; } = default!;

    private string? _selectedFileName;

    private Modal? ModalInstructions;

    /// <summary>The customer of the instruction being edited; the admin may move it to another one.</summary>
    private int? _editingCustomerId;

    private const string SharedCustomerText = "مشترک (بدون مشتری)";

    protected override async Task OnInitializedAsync()
    {
        await LoadInstructionsAsync();
    }

    /// <summary>The owner's name as the API reports it; a legacy instruction has none.</summary>
    private static string CustomerLabel(RagInstructionDto instruction)
        => instruction.CustomerId is null
            ? SharedCustomerText
            : (string.IsNullOrWhiteSpace(instruction.CustomerName) ? $"#{instruction.CustomerId}" : instruction.CustomerName);

    private async Task OpenInstructionsModal()
    {
        await LoadInstructionsAsync();

        if (ModalInstructions is not null)
        {
            await ModalInstructions.Open(new MouseEventArgs());
        }
    }

    private async Task LoadInstructionsAsync()
    {
        IsLoading = true;

        try
        {
            Instructions = await ApiClient.GetFromJsonAsync<List<RagInstructionDto>>("api/rag/instructions") ?? [];
        }
        catch (HttpRequestException ex)
        {
            Instructions ??= [];

            Notification.Show(ApiErrorMessage.Extract(ex.StatusCode is { } code ? (int)code : 500, null), "error");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>The admin picked another customer: show that customer's instructions (what was typed stays).</summary>
    private async Task OnScopeChangedAsync() => await LoadInstructionsAsync();

    private async Task OnFileSelected(InputFileChangeEventArgs args)
    {
        try
        {
            using var stream = args.File.OpenReadStream(MaxUploadSize);

            using var reader = new StreamReader(stream);

            Request.Content = await reader.ReadToEndAsync();

            _selectedFileName = args.File.Name;
        }
        catch (IOException)
        {
            Notification.Show($"حجم فایل نباید بیشتر از {MaxUploadSize / (1024 * 1024)} مگابایت باشد.", "warning");
        }
    }

    private async Task StartEditAsync(RagInstructionDto instruction)
    {
        EditingId = instruction.Id;

        _editingCustomerId = instruction.CustomerId;

        _selectedFileName = null;

        // The list is a modal: close it so the form being filled is in view.
        if (ModalInstructions is not null)
        {
            await ModalInstructions.Close(new MouseEventArgs());
        }

        Request = new RagInstructionDto
        {
            Id = instruction.Id,
            CustomerId = instruction.CustomerId,
            DocType = instruction.DocType,
            Key = instruction.Key ?? string.Empty,
            Category = instruction.Category ?? string.Empty,
            Tags = instruction.Tags ?? string.Empty,
            Content = instruction.Content,
            IsSystematic = instruction.IsSystematic,
            IsActive = instruction.IsActive,
            CreateDateTime = instruction.CreateDateTime,
            LastUpdateDateTime = instruction.LastUpdateDateTime
        };

        // The form sits above the list: bring it into view.
        await Js.InvokeVoidAsync("siloUi.scrollToId", "instruction-form");
    }

    private void ResetForm()
    {
        EditingId = null;

        _editingCustomerId = null;

        _selectedFileName = null;

        Request = NewModel();
    }

    private async Task SaveAsync()
    {
        var invalid = RagInstructionRules.Validate(Request.Content, Request.Key, Request.Category, Request.Tags);

        if (invalid is not null)
        {
            Notification.Show(invalid, "warning");
            return;
        }

        // Instructions are customer-wide: a new one needs a customer (see DataScopePicker).
        if (EditingId is null && ApiClient.CustomerId is null)
        {
            Notification.Show("ابتدا یک مشتری انتخاب کنید؛ هر دستورالعمل باید متعلق به یک مشتری باشد.", "warning");
            return;
        }

        IsSaving = true;

        try
        {
            var wasEditing = EditingId is not null;

            HttpResponseMessage response;

            if (EditingId is null)
            {
                response = await ApiClient.PostAsJsonAsync("api/rag/instructions", new CreateRagInstructionCommand
                {
                    DocType = Request.DocType,
                    Key = RagInstructionRules.NormalizeOptional(Request.Key),
                    Category = RagInstructionRules.NormalizeOptional(Request.Category),
                    Tags = RagInstructionRules.NormalizeOptional(Request.Tags),
                    Content = Request.Content,
                    IsSystematic = Request.IsSystematic
                });
            }
            else
            {
                response = await ApiClient.PutAsJsonAsync($"api/rag/instructions/{EditingId}", new UpdateRagInstructionCommand
                {
                    CustomerId = _editingCustomerId,
                    DocType = Request.DocType,
                    Key = RagInstructionRules.NormalizeOptional(Request.Key),
                    Category = RagInstructionRules.NormalizeOptional(Request.Category),
                    Tags = RagInstructionRules.NormalizeOptional(Request.Tags),
                    Content = Request.Content,
                    IsSystematic = Request.IsSystematic,
                    IsActive = Request.IsActive
                });
            }

            if (!response.IsSuccessStatusCode)
            {
                await ShowFailureAsync(response);

                // The instruction is gone (deleted elsewhere): leave edit mode and show what is left.
                if (response.StatusCode == HttpStatusCode.NotFound && wasEditing)
                {
                    ResetForm();

                    await LoadInstructionsAsync();
                }

                return;
            }

            Notification.Show(wasEditing ? "دستورالعمل با موفقیت به‌روزرسانی شد." : "دستورالعمل با موفقیت ثبت شد.", "success");

            ResetForm();

            await LoadInstructionsAsync();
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

    private async Task DeleteAsync(Guid id)
    {
        var dialogResult = await Dialog.ConfirmAsync(
            "آیا از حذف این دستورالعمل اطمینان دارید؟",
            "توجه",
            "حذف",
            "انصراف");

        if (!dialogResult)
        {
            return;
        }

        IsSaving = true;

        try
        {
            var response = await ApiClient.DeleteAsync($"api/rag/instructions/{id}");

            if (!response.IsSuccessStatusCode)
            {
                await ShowFailureAsync(response);
            }
            else
            {
                Notification.Show("دستورالعمل حذف شد.", "success");
            }

            if (EditingId == id)
            {
                ResetForm();
            }

            await LoadInstructionsAsync();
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

    private static RagInstructionDto NewModel()
        => new()
        {
            DocType = RagDocType.GeneralChat,
            Key = string.Empty,
            Category = string.Empty,
            Tags = string.Empty,
            Content = string.Empty,
            IsSystematic = false,
            IsActive = true
        };
}
