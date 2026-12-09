namespace SiloAI.Application.Shared.Features;

/// <summary>
/// Edits the descriptive data of a knowledge document and, for an admin, moves it to another
/// workspace. The file itself is replaced with the rebuild endpoint, not here.
/// </summary>
public class UpdateRagDocumentCommand : IRequest<RagDocumentDto?>
{
    public Guid Id { get; set; }

    /// <summary>
    /// Move the document to this workspace (admin only). Null keeps the current one. Moving drops the
    /// related account (an account belongs to one customer, so to one workspace).
    /// </summary>
    public int? WorkspaceId { get; set; }

    /// <summary>Null keeps the current document type.</summary>
    public RagDocType? DocType { get; set; }

    public string? Key { get; set; }
    public string? Category { get; set; }
    public string? Tags { get; set; }
    public string? UpdaterUserId { get; set; }
}
