using System.Text.Json;

namespace SiloAI.Application.Shared;

/// <summary>
/// Turns a failed API response into one sentence an admin can read. The API answers errors in a few
/// shapes (<c>{ "message": ... }</c>, the <see cref="ApiResponse"/> envelope with <c>Messages</c>, a
/// problem-details <c>title</c>, or nothing at all, as for a bare 404), so each page used to show raw
/// JSON or just an exception. Pure, so it is unit tested.
/// </summary>
public static class ApiErrorMessage
{
    public static string Extract(int statusCode, string? body)
    {
        var fromBody = TryReadBody(body);

        if (!string.IsNullOrWhiteSpace(fromBody))
            return fromBody;

        return statusCode switch
        {
            400 => "درخواست نامعتبر است.",
            401 => "نشست شما منقضی شده است؛ دوباره وارد شوید.",
            403 => "دسترسی به این عملیات مجاز نیست.",
            404 => "مورد درخواستی یافت نشد؛ ممکن است حذف شده یا متعلق به مشتری دیگری باشد.",
            _ => $"خطای سرور ({statusCode}). دوباره تلاش کنید."
        };
    }

    private static string? TryReadBody(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        var text = body.Trim();

        // Plain text is shown as it is; HTML error pages and anything long are not.
        if (text[0] != '{')
            return text[0] == '<' || text.Length > 300 ? null : text;

        try
        {
            using var document = JsonDocument.Parse(text);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return null;

            string? title = null;

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(property.Name, "message", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String)
                {
                    return property.Value.GetString();
                }

                if (string.Equals(property.Name, "messages", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.Array)
                {
                    var messages = property.Value.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.String)
                        .Select(item => item.GetString())
                        .Where(item => !string.IsNullOrWhiteSpace(item))
                        .ToList();

                    if (messages.Count > 0)
                        return string.Join(" ", messages);
                }

                if (string.Equals(property.Name, "title", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String)
                {
                    title = property.Value.GetString();
                }
            }

            return title;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
