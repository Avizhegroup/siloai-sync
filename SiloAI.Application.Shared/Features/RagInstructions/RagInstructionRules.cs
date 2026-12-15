namespace SiloAI.Application.Shared.Features;

/// <summary>
/// Pure rules for creating and editing a RAG instruction (no database), so every branch is unit
/// tested. Handlers apply them; the admin page mirrors the limits so a form never sends a value the
/// API would refuse.
/// </summary>
public static class RagInstructionRules
{
    public const int KeyMaxLength = 200;
    public const int CategoryMaxLength = 150;
    public const int TagsMaxLength = 1000;

    /// <summary>Trims an optional text; blank means "not set" (null).</summary>
    public static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();

        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// Returns the first problem with an instruction's texts (a Farsi message for the admin), or null
    /// when they are acceptable. The content is required; the optional fields only have a length limit.
    /// </summary>
    public static string? Validate(string? content, string? key, string? category, string? tags)
    {
        if (string.IsNullOrWhiteSpace(content))
            return "محتوای دستورالعمل الزامی است.";

        return ValidateMetadata(key, category, tags);
    }

    /// <summary>
    /// The optional descriptive texts shared by instructions and knowledge documents (key, category,
    /// tags): only a length limit, the same as their database columns.
    /// </summary>
    public static string? ValidateMetadata(string? key, string? category, string? tags)
    {
        if (NormalizeOptional(key)?.Length > KeyMaxLength)
            return $"طول کلید نباید بیشتر از {KeyMaxLength} نویسه باشد.";

        if (NormalizeOptional(category)?.Length > CategoryMaxLength)
            return $"طول دسته‌بندی نباید بیشتر از {CategoryMaxLength} نویسه باشد.";

        if (NormalizeOptional(tags)?.Length > TagsMaxLength)
            return $"طول برچسب‌ها نباید بیشتر از {TagsMaxLength} نویسه باشد.";

        return null;
    }

    /// <summary>True when an update asks to move a record to another owner (workspace or customer id; null = keep the owner).</summary>
    public static bool OwnerChanged(int? currentCustomerId, int? requestedCustomerId)
        => requestedCustomerId.HasValue && requestedCustomerId != currentCustomerId;

    /// <summary>
    /// Only an admin may move an instruction or a knowledge document to another workspace or customer,
    /// and only to a real id. Returns the error message, or null when the request is allowed (including when
    /// it does not change the owner). That the target exists is checked against the database.
    /// </summary>
    public static string? OwnerChangeError(bool isAdmin, int? currentCustomerId, int? requestedCustomerId)
    {
        if (!OwnerChanged(currentCustomerId, requestedCustomerId))
            return null;

        if (requestedCustomerId <= 0)
            return "فضای کار یا مشتری انتخاب‌شده نامعتبر است.";

        return isAdmin ? null : "فقط مدیر می‌تواند فضای کار یا مشتری را تغییر دهد.";
    }

    /// <summary>
    /// Only one systematic instruction may exist per customer and document type. When an instruction
    /// is edited the check is needed only if it <i>becomes</i> systematic: re-saving one that already
    /// is (maybe from data created before the rule) must keep working.
    /// </summary>
    public static bool MustCheckSystematicUniqueness(bool wasSystematic, bool isSystematic)
        => isSystematic && !wasSystematic;

    /// <summary>
    /// Same rule when the record may also be moved: moving a systematic instruction to another
    /// customer must check that customer's own systematic instruction too.
    /// </summary>
    public static bool MustCheckSystematicUniqueness(bool wasSystematic, bool isSystematic, bool ownerChanged)
        => isSystematic && (!wasSystematic || ownerChanged);
}
