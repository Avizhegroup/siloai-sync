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

    /// <summary>The workspace of the instruction: where a new one is created, or the one an edited one is moved to.</summary>
    private int? _workspaceId;

    /// <summary>The one customer the instruction is limited to; null = every customer of the workspace.</summary>
    private int? _customerId;

    protected override async Task OnInitializedAsync()
    {
        // Instructions belong to workspaces and are chosen in the form: drop a customer / related
        // account left over from the Chat page so it can never leak into a request through the headers.
        ApiClient.CustomerId = null;
        ApiClient.RelatedAccountId = null;

        await LoadInstructionsAsync();
    }

    /// <summary>The customer an instruction is limited to, as the API reports its name.</summary>
    private static string CustomerLabel(RagInstructionDto instruction)
        => string.IsNullOrWhiteSpace(instruction.CustomerName) ? $"#{instruction.CustomerId}" : instruction.CustomerName;

    /// <summary>Another workspace: the chosen customer must belong to it, so the choice is cleared.</summary>
    private void OnWorkspaceChanged(int? workspaceId)
    {
        if (_workspaceId == workspaceId)
        {
            return;
        }

        _workspaceId = workspaceId;
        _customerId = null;
    }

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

        _workspaceId = instruction.WorkspaceId;

        _customerId = instruction.CustomerId;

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

        _customerId = null;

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

        // Every instruction belongs to a workspace (and optionally to one customer of it).
        if (_workspaceId is null)
        {
            Notification.Show("ابتدا یک فضای کار انتخاب کنید؛ هر دستورالعمل باید متعلق به یک فضای کار باشد.", "warning");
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
                    WorkspaceId = _workspaceId,
                    CustomerId = _customerId,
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
                    WorkspaceId = _workspaceId,
                    CustomerId = _customerId,
                    WorkspaceWide = _customerId is null,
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
