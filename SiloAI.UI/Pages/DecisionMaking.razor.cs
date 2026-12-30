using System.Globalization;
using System.Net;
using System.Text.Json;

namespace SiloAI.UI.Pages;

public partial class DecisionMaking
{
    private sealed class QuestionForm
    {
        public string Id { get; set; } = string.Empty;
        public string Type { get; set; } = DecisionRules.Noul;
        public string Instructions { get; set; } = string.Empty;
        public string Criteria { get; set; } = string.Empty;
    }

    private sealed record TypeOption(string Value, string Text);

    private sealed record class AnswerRow(string QuestionId, DecisionAnswerDto Answer);

    private static readonly List<TypeOption> Types =
    [
        new(DecisionRules.Noul, "بله / خیر (noul)"),
        new(DecisionRules.Choice, "انتخاب (choice)"),
        new(DecisionRules.Score, "امتیاز (score)")
    ];

    private string _state = string.Empty;
    private readonly List<QuestionForm> _questions = [new() { Id = "q1" }];
    private DecisionResponse? _result;
    private bool _isSending;

    [Inject] public AiApiClient ApiClient { get; set; } = default!;

    [CascadingParameter] public TelerikNotification? Notification { get; set; }

    private static string CriteriaHint(string type) => type switch
    {
        DecisionRules.Choice => "هر خط یک گزینه به شکل key: توضیح (حداقل دو گزینه).",
        DecisionRules.Score => "هر خط یک سطح، از کمترین به بیشترین (۲ تا ۱۰ سطح).",
        _ => "اختیاری؛ خط‌هایی به شکل true: توضیح و false: توضیح."
    };

    private void AddQuestion() => _questions.Add(new QuestionForm { Id = $"q{_questions.Count + 1}" });

    private void RemoveQuestion(QuestionForm question) => _questions.Remove(question);

    private void LoadSample()
    {
        _state = "معنای زندگی چیست؟";
        _questions.Clear();
        _questions.Add(new QuestionForm
        {
            Id = "is_philosophical",
            Instructions = "آیا این سوال جنبه فلسفی دارد؟",
            Criteria = "true: سوال فلسفی است\nfalse: سوال فلسفی نیست"
        });
        _questions.Add(new QuestionForm
        {
            Id = "complexity",
            Type = DecisionRules.Choice,
            Instructions = "سطح پیچیدگی سوال چقدر است؟",
            Criteria = "low: ساده\nmedium: متوسط\nhigh: پیچیده"
        });
        _result = null;
    }

    /// <summary>A state that is a JSON object or array is sent as such; anything else is plain text.</summary>
    private static JsonElement ParseState(string state)
    {
        var text = state.Trim();

        if (text.StartsWith('{') || text.StartsWith('['))
        {
            try
            {
                return JsonSerializer.Deserialize<JsonElement>(text);
            }
            catch (JsonException)
            {
                // Not JSON after all: send it as text.
            }
        }

        return JsonSerializer.SerializeToElement(text);
    }

    private async Task SendAsync()
    {
        if (_isSending) return;

        if (_questions.Any(q => string.IsNullOrWhiteSpace(q.Id))
            || _questions.Select(q => q.Id.Trim()).Distinct().Count() != _questions.Count)
        {
            Notification?.Show("هر پرسش باید شناسه‌ای یکتا داشته باشد.", "error");
            return;
        }

        var request = new DecisionRequest
        {
            State = ParseState(_state),
            Questions = _questions.ToDictionary(q => q.Id.Trim(), q => new DecisionQuestionDto
            {
                Type = q.Type,
                Instructions = string.IsNullOrWhiteSpace(q.Instructions)
                    ? null
                    : JsonSerializer.SerializeToElement(q.Instructions.Trim()),
                Criteria = DecisionRules.BuildCriteria(q.Type, q.Criteria)
            }),
            RequestId = Guid.NewGuid()
        };

        var problem = DecisionRules.Validate(request);

        if (problem is not null)
        {
            Notification?.Show(problem, "error");
            return;
        }

        _isSending = true;
        _result = null;

        try
        {
            var response = await ApiClient.PostAsJsonAsync("api/decisions", request);

            if (!response.IsSuccessStatusCode)
            {
                Notification?.Show(await ReadErrorAsync(response), "error");
                return;
            }

            _result = await response.Content.ReadFromJsonAsync<DecisionResponse>();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            Notification?.Show("ارتباط با سرور برقرار نشد یا پاسخ نامعتبر بود.", "error");
        }
        finally
        {
            _isSending = false;
        }
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Describe(DecisionAnswerDto answer) => answer.Type switch
    {
        DecisionRules.Noul => $"true: {Format(answer.Noul ?? 0)}",
        DecisionRules.Choice => answer.Choice ?? "—",
        DecisionRules.Score => Format(answer.Score ?? 0),
        _ => "مدل به این پرسش پاسخ نداد"
    };

    private static string Probabilities(DecisionAnswerDto answer)
        => answer.Probabilities is { Count: > 0 } p
            ? string.Join(" | ", p.Select(x => $"{x.Key}: {Format(x.Value)}"))
            : "—";

    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.PaymentRequired)
            return "اعتبار مشتری به پایان رسیده است.";

        try
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorBody>();
            if (!string.IsNullOrWhiteSpace(error?.Message)) return error.Message;
        }
        catch { /* not JSON */ }

        return $"خطا در تصمیم‌گیری ({(int)response.StatusCode}).";
    }

    private sealed class ErrorBody { public string? Message { get; set; } }
}
