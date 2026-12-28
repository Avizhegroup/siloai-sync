using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using SiloAI.Application.Shared;
using SiloAI.Shared;
using SiloAI.UI.Components;
using Telerik.Blazor;
using static Telerik.Blazor.ThemeConstants;

namespace SiloAI.UI.Pages;

public partial class Knowledge
{
    public List<RagDocumentDto>? _documents;
    public bool _isLoading;
    public bool _isUploading;
    public string _key = string.Empty;
    public string _category = string.Empty;
    public string _tags = string.Empty;
    public int? _rebuildChunkCount;
    public const long MaxUploadSize = 25 * 1024 * 1024;
    public bool _showRebuildResult;

    public RagDocType _docType = RagDocType.GeneralChat;
    public RagDocumentDto? _rebuildTarget;
    public IBrowserFile? _selectedFile;
    public IBrowserFile? _rebuildFile;

    public Modal? ModalKnowledgeFiles;

    /// <summary>The document being edited (null = the form uploads a new file).</summary>
    public RagDocumentDto? _editingDocument;

    /// <summary>The workspace of the document: where a new file is uploaded, or the one an edited document is moved to.</summary>
    public int? _workspaceId;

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
    }
];

    [Inject] public AiApiClient ApiClient { get; set; }

    [CascadingParameter] public TelerikNotification Notification { get; set; }

    [CascadingParameter] public DialogFactory Dialog { get; set; }

    protected override async Task OnInitializedAsync()
    {
        // Documents belong to workspaces and are chosen in the form: drop a customer / related account
        // left over from the Chat page so it can never leak into an upload through the request headers.
        ApiClient.CustomerId = null;
        ApiClient.RelatedAccountId = null;

        await LoadDocumentsAsync();
    }

    private async Task LoadDocumentsAsync()
    {
        _isLoading = true;

        _documents =  await ApiClient.GetFromJsonAsync<List<RagDocumentDto>>("api/rag/documents");
      
        _isLoading = false;
        
    }

    private async Task OnOpenKnowledgeFilesModal(MouseEventArgs e)
    {
        await LoadDocumentsAsync();

        if (ModalKnowledgeFiles is not null)
        {
            await ModalKnowledgeFiles.Open(e);
        }
    }

    private void OnFileSelected(InputFileChangeEventArgs args)
    {
        _selectedFile = args.File;
    }

    private async Task OnRebuildFileSelected(InputFileChangeEventArgs args)
    {
        _rebuildFile = args.File;

        await RebuildAsync();
    }

    private async Task StartEditAsync(RagDocumentDto document)
    {
        _editingDocument = document;
        _workspaceId = document.WorkspaceId;
        _docType = document.DocType;
        _key = document.Key ?? string.Empty;
        _category = document.Category ?? string.Empty;
        _tags = document.Tags ?? string.Empty;
        _selectedFile = null;
        _rebuildTarget = null;

        // The list is a modal: close it so the form being edited is in view.
        if (ModalKnowledgeFiles is not null)
        {
            await ModalKnowledgeFiles.Close(new MouseEventArgs());
        }
    }

    private void CancelEdit()
    {
        _editingDocument = null;
        _workspaceId = null;
        _docType = RagDocType.GeneralChat;
        _key = string.Empty;
        _category = string.Empty;
        _tags = string.Empty;
    }

    private async Task UpdateAsync()
    {
        if (_editingDocument is null)
        {
            return;
        }

        var invalid = RagInstructionRules.ValidateMetadata(_key, _category, _tags);

        if (invalid is not null)
        {
            Notification.Show(invalid, "warning");
            return;
        }

        _isUploading = true;

        try
        {
            var response = await ApiClient.PutAsJsonAsync($"api/rag/documents/{_editingDocument.Id}", new UpdateRagDocumentCommand
            {
                WorkspaceId = _workspaceId,
                DocType = _docType,
                Key = RagInstructionRules.NormalizeOptional(_key),
                Category = RagInstructionRules.NormalizeOptional(_category),
                Tags = RagInstructionRules.NormalizeOptional(_tags)
            });

            if (!await EnsureSuccessAsync(response))
            {
                return;
            }

            Notification.Show("فایل دانش با موفقیت به‌روزرسانی شد.", "success");

            CancelEdit();

            await LoadDocumentsAsync();
        }
        catch (HttpRequestException)
        {
            Notification.Show("ارتباط با سرویس برقرار نشد؛ دوباره تلاش کنید.", "error");
        }
        finally
        {
            _isUploading = false;
        }
    }

    private void StartRebuild(RagDocumentDto document)
    {
        _rebuildTarget = document;
        _rebuildFile = null;
    }

    private async Task UploadAsync()
    {
        if (_selectedFile is null)
        {
            return;
        }

        // Every document belongs to a workspace: the admin picks it in the form.
        if (_workspaceId is null)
        {
            Notification.Show("ابتدا یک فضای کار انتخاب کنید؛ هر سند باید متعلق به یک فضای کار باشد.", "warning");
            return;
        }

        _isUploading = true;

        using var content = new MultipartFormDataContent();

        using var stream = _selectedFile.OpenReadStream(MaxUploadSize);

        using var fileContent = new StreamContent(stream);

        fileContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(
                    string.IsNullOrWhiteSpace(_selectedFile.ContentType)
                        ? "application/octet-stream"
                        : _selectedFile.ContentType);

        content.Add(fileContent, "file", _selectedFile.Name);

        content.Add(new StringContent(_workspaceId.Value.ToString()), "workspaceId");

        content.Add(new StringContent(_docType.ToString()), "docType");

        if (!string.IsNullOrWhiteSpace(_key))
        {   content.Add(
                new StringContent(_key.Trim()),
                "key");
        }

        if (!string.IsNullOrWhiteSpace(_category))
        {
            content.Add(
                    new StringContent(_category),
                    "category");
        }

        if (!string.IsNullOrWhiteSpace(_tags))
        {
            content.Add(
                    new StringContent(_tags),
                    "tags");
        }

        var response = await ApiClient.PostMultipartAsync("api/rag/documents", content);

            if (!await EnsureSuccessAsync(response))
            {
                _isUploading = false;
                return;
            }

            var result = await response.Content.ReadFromJsonAsync<RagUploadResponseDto>();

            if (result is { ProcessingStatus: "Failed" })
            {
                Notification.Show($"بارگذاری انجام شد اما پردازش با خطا مواجه شد: {result.ProcessingError}","warning");
            }

            else
            {
                Notification.Show($"بارگذاری انجام شد. تعداد قطعات: {result?.ChunkCount ?? 0}", "success");
            }

            _selectedFile = null;

            _docType = RagDocType.GeneralChat;

            _key = string.Empty;

            _category = string.Empty;

            _tags = string.Empty;

            await LoadDocumentsAsync();
    
            _isUploading = false;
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

        _isUploading = true;

       
        var response = await ApiClient.DeleteAsync($"api/rag/documents/{id}");

        if (!await EnsureSuccessAsync(response))
        {
            _isUploading = false;
            return;
        }

        await LoadDocumentsAsync();
     
        _isUploading = false;
    }

    private async Task RebuildAsync()
    {
        if (_rebuildTarget is null || _rebuildFile is null)
        {
            return;
        }

        _isUploading = true;

         using var content = new MultipartFormDataContent();

         using var stream = _rebuildFile.OpenReadStream(MaxUploadSize);

         using var fileContent = new StreamContent(stream);

         fileContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue(
                    string.IsNullOrWhiteSpace(_rebuildFile.ContentType)
                        ? "application/octet-stream"
                        : _rebuildFile.ContentType);

          content.Add( fileContent,"file", _rebuildFile.Name);

         var response = await ApiClient.PostMultipartAsync( $"api/rag/documents/{_rebuildTarget.Id}/rebuild",content);

         if (!await EnsureSuccessAsync(response))
         {
             _isUploading = false;
             return;
         }

         var result = await response.Content.ReadFromJsonAsync<RagUploadResponseDto>();

         if (result is { ProcessingStatus: "Failed" })
            {
                Notification.Show( $"بازسازی با خطا مواجه شد: {result.ProcessingError}","warning");

                return;
            }

          await LoadDocumentsAsync();

         _rebuildChunkCount = result?.ChunkCount ?? 0;

         _rebuildTarget = null;

         _rebuildFile = null;

        _showRebuildResult = true;

        StateHasChanged();

        _isUploading = false;
        
    }

    /// <summary>A failed call shows the API's own message (not a raw exception) and leaves the page usable.</summary>
    private async Task<bool> EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return true;
        }

        var body = await response.Content.ReadAsStringAsync();

        Notification.Show(ApiErrorMessage.Extract((int)response.StatusCode, body), "error");

        return false;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        if (bytes < 1024 * 1024)
        {
            return $"{bytes / 1024d:F1} KB";
        }

        if (bytes < 1024L * 1024 * 1024)
        {
            return $"{bytes / (1024d * 1024):F1} MB";
        }

        return $"{bytes / (1024d * 1024 * 1024):F1} GB";
    }
}
