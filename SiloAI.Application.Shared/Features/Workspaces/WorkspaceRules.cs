namespace SiloAI.Application.Shared.Features;

/// <summary>The workspace a write (a document upload, a new instruction) lands in, or why it cannot.</summary>
public sealed record WriteWorkspaceResult(int? WorkspaceId, string? Error)
{
    public static WriteWorkspaceResult Ok(int workspaceId) => new(workspaceId, null);
    public static WriteWorkspaceResult Fail(string error) => new(null, error);
}

/// <summary>Where an instruction ends up: its workspace and, optionally, its customer.</summary>
public sealed record InstructionOwnerPlan(int WorkspaceId, int? CustomerId, string? Error)
{
    public static InstructionOwnerPlan Fail(string error) => new(0, null, error);
}

/// <summary>
/// Pure rules of the workspace model (no database), so every branch is unit tested; handlers load
/// the facts (does the customer exist, which workspace is it in) and apply the plan.
///  - a workspace holds customers; a customer belongs to exactly one workspace;
///  - a RAG document belongs to a workspace (optionally private to one related account);
///  - an instruction belongs to a workspace and optionally to one customer of it: with a customer it
///    applies to that customer only, without one it applies to every customer of the workspace.
/// </summary>
public static class WorkspaceRules
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    /// <summary>The first problem with a workspace's name / description (a Farsi message), or null.</summary>
    public static string? Validate(string? name, string? description)
    {
        var trimmed = name?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return "نام فضای کار الزامی است.";

        if (trimmed.Length > NameMaxLength)
            return $"طول نام فضای کار نباید بیشتر از {NameMaxLength} نویسه باشد.";

        if (description?.Trim().Length > DescriptionMaxLength)
            return $"طول توضیحات نباید بیشتر از {DescriptionMaxLength} نویسه باشد.";

        return null;
    }

    /// <summary>
    /// The message that refuses deleting a workspace that still holds something, or null when it is
    /// empty. Customers, documents and instructions are never deleted along with a workspace.
    /// </summary>
    public static string? DeleteBlockedReason(int customerCount, int documentCount, int instructionCount)
    {
        if (customerCount == 0 && documentCount == 0 && instructionCount == 0)
            return null;

        var parts = new List<string>();

        if (customerCount > 0) parts.Add($"{customerCount} مشتری");
        if (documentCount > 0) parts.Add($"{documentCount} فایل دانش");
        if (instructionCount > 0) parts.Add($"{instructionCount} دستورالعمل");

        return $"این فضای کار قابل حذف نیست؛ هنوز شامل {string.Join("، ", parts)} است. ابتدا آن‌ها را به فضای کار دیگری منتقل کنید.";
    }

    /// <summary>
    /// The workspace a new document (or any new workspace-owned row) is written to. A customer's key
    /// writes to its customer's workspace only; an admin picks one (or works through a customer, whose
    /// workspace is then the default). A document private to a related account must live in that
    /// account's customer's workspace.
    /// </summary>
    public static WriteWorkspaceResult ResolveWriteWorkspace(
        bool isAdmin, int? scopeWorkspaceId, int? requestedWorkspaceId, bool hasRelatedAccount)
    {
        if (!isAdmin)
        {
            if (scopeWorkspaceId is null)
                return WriteWorkspaceResult.Fail("This API key has no customer, so it cannot create documents or instructions.");

            if (requestedWorkspaceId.HasValue && requestedWorkspaceId != scopeWorkspaceId)
                return WriteWorkspaceResult.Fail("A customer can only write to its own workspace.");

            return WriteWorkspaceResult.Ok(scopeWorkspaceId.Value);
        }

        var target = requestedWorkspaceId ?? scopeWorkspaceId;

        if (target is null)
            return WriteWorkspaceResult.Fail("Choose a workspace first: every document and instruction belongs to a workspace.");

        if (target <= 0)
            return WriteWorkspaceResult.Fail("The chosen workspace is not valid.");

        if (hasRelatedAccount && scopeWorkspaceId.HasValue && scopeWorkspaceId != target)
            return WriteWorkspaceResult.Fail("The related account belongs to a customer of another workspace.");

        return WriteWorkspaceResult.Ok(target.Value);
    }

    /// <summary>
    /// Owner of a new instruction inside <paramref name="workspaceId"/>: no customer = the whole
    /// workspace; a customer must exist and belong to that workspace
    /// (<paramref name="customerWorkspaceId"/> = that customer's workspace, null when it does not exist).
    /// </summary>
    public static InstructionOwnerPlan PlanNewInstructionOwner(int workspaceId, int? requestedCustomerId, int? customerWorkspaceId)
    {
        if (requestedCustomerId is null)
            return new InstructionOwnerPlan(workspaceId, null, null);

        if (customerWorkspaceId is null)
            return InstructionOwnerPlan.Fail("مشتری انتخاب‌شده یافت نشد.");

        if (customerWorkspaceId != workspaceId)
            return InstructionOwnerPlan.Fail("مشتری انتخاب‌شده عضو این فضای کار نیست.");

        return new InstructionOwnerPlan(workspaceId, requestedCustomerId, null);
    }

    /// <summary>
    /// Owner of an edited instruction. <paramref name="requestedWorkspaceId"/> null keeps the
    /// workspace; <paramref name="workspaceWide"/> makes it apply to the whole workspace (no
    /// customer); otherwise <paramref name="requestedCustomerId"/> null keeps the customer. A kept
    /// customer cannot follow the instruction into another workspace.
    /// </summary>
    public static InstructionOwnerPlan PlanInstructionOwner(
        int currentWorkspaceId, int? currentCustomerId,
        int? requestedWorkspaceId, int? requestedCustomerId, bool workspaceWide,
        int? requestedCustomerWorkspaceId)
    {
        var targetWorkspace = requestedWorkspaceId ?? currentWorkspaceId;

        if (workspaceWide && requestedCustomerId.HasValue)
            return InstructionOwnerPlan.Fail("دستورالعمل یا برای همه‌ی مشتریان فضای کار است یا برای یک مشتری؛ هر دو ممکن نیست.");

        if (workspaceWide)
            return new InstructionOwnerPlan(targetWorkspace, null, null);

        if (requestedCustomerId.HasValue)
            return PlanNewInstructionOwner(targetWorkspace, requestedCustomerId, requestedCustomerWorkspaceId);

        if (currentCustomerId.HasValue && targetWorkspace != currentWorkspaceId)
            return InstructionOwnerPlan.Fail("این دستورالعمل مخصوص یک مشتری است؛ برای انتقال به فضای کار دیگر، مشتری‌ای از آن فضا انتخاب کنید یا آن را برای همه‌ی مشتریان فضای کار قرار دهید.");

        return new InstructionOwnerPlan(targetWorkspace, currentCustomerId, null);
    }
}
