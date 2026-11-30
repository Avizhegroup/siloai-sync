using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using SiloAI.UI.Components;
using Telerik.Blazor;

namespace SiloAI.UI.Pages;
public partial class RagInstructions
{
    public bool IsLoading = true;
    public bool IsSaving;
    public Guid? EditingId;
    public List<RagInstructionDto>? Instructions;
    public RagInstructionDto Request;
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

    [Inject] public AiApiClient ApiClient { get; set; }

    [CascadingParameter] public TelerikNotification Notification { get; set; }
    [CascadingParameter] public DialogFactory Dialog { get; set; }

    private Modal? ModalInstructions;

    protected override async Task OnInitializedAsync()
    {
        Request = NewModel();

        await LoadInstructionsAsync();
    }

    private async Task LoadInstructionsAsync()
    {
        IsLoading = true;
      
        Instructions = await ApiClient.GetFromJsonAsync<List<RagInstructionDto>>("api/rag/instructions");
    
        IsLoading = false;
        
    }

    private async Task OnFileSelected(InputFileChangeEventArgs args)
    {
       using var stream = args.File.OpenReadStream(MaxUploadSize);

       using var reader = new StreamReader(stream);

       Request.Content = await reader.ReadToEndAsync();
   
    }

    private async Task StartEdit(RagInstructionDto instruction)
    {
        EditingId = instruction.Id;

        Request = new RagInstructionDto
        {
            Id = instruction.Id,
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

        if (ModalInstructions is not null)
        {
            await ModalInstructions.Close(new MouseEventArgs());
        }
    }

    private void ResetForm()
    {
        EditingId = null;

        Request = NewModel();
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Request.Content)) return;

        // Instructions are customer-wide: a new one needs a customer (see DataScopePicker).
        if (EditingId is null && ApiClient.CustomerId is null)
        {
            Notification.Show("ابتدا یک مشتری انتخاب کنید؛ هر دستورالعمل باید متعلق به یک مشتری باشد.", "warning");
            return;
        }

        System.Diagnostics.Debug.WriteLine($"[RagInstructions.SaveAsync] EditingId={EditingId}, Content.Length={Request.Content?.Length}, Content='{Request.Content}'");

        IsSaving = true;
       
        HttpResponseMessage response;

        if (EditingId is null)
            {
              response = await ApiClient.PostAsJsonAsync("api/rag/instructions", new CreateRagInstructionCommand
                {
                    DocType = Request.DocType,
                    Key = string.IsNullOrWhiteSpace(Request.Key) ? null : Request.Key.Trim(),
                    Category = Request.Category,
                    Tags = Request.Tags,
                    Content = Request.Content,
                    IsSystematic = Request.IsSystematic
                });
            }

            else
            {
                response = await ApiClient.PutAsJsonAsync($"api/rag/instructions/{EditingId}", new UpdateRagInstructionCommand
                {
                    DocType = Request.DocType,
                    Key = string.IsNullOrWhiteSpace(Request.Key) ? null : Request.Key.Trim(),
                    Category = Request.Category,
                    Tags = Request.Tags,
                    Content = Request.Content,
                    IsSystematic = Request.IsSystematic,
                    IsActive = Request.IsActive
                });
            }

            response.EnsureSuccessStatusCode();

            Notification.Show(EditingId is null ? "دستورالعمل با موفقیت ثبت شد." : "دستورالعمل با موفقیت به‌روزرسانی شد.", "success");

            ResetForm();

            await LoadInstructionsAsync();
      
            IsSaving = false;
    }

    private async Task DeleteAsync(Guid id)
    {
        var dialogResult = await Dialog.ConfirmAsync(
       "آیا از حذف این فایل اطمینان دارید؟",
       "توجه",
        "حذف",
       "انصراف");

        if (!dialogResult)
        {
            return;
        }

        IsSaving = true;


        var response = await ApiClient.DeleteAsync($"api/rag/instructions/{id}");

        response.EnsureSuccessStatusCode();

        if (EditingId == id)
        {
            ResetForm();
        }

        await LoadInstructionsAsync();
      
         IsSaving = false;
        
    }

    private RagInstructionDto NewModel()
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

    private async Task OpenInstructionsModal()
    {
        await LoadInstructionsAsync();

        if (ModalInstructions is not null)
        {
            await ModalInstructions.Open(new MouseEventArgs());
        }
    }
}
