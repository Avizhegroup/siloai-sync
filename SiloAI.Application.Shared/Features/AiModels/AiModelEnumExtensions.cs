namespace SiloAI.Application.Shared.Features;

public static class AiModelKindExtensions
{
    public static string ToDisplay(this AiModelKind kind) => kind switch
    {
        AiModelKind.Rag => "مدل بازیابی (RAG)",
        AiModelKind.Normal => "مدل عمومی",
        AiModelKind.ImageGeneration => "مدل تولید تصویر",
        AiModelKind.SpeechToText => "مدل گفتار به متن",
        AiModelKind.TextToSpeech => "مدل متن به گفتار",
        AiModelKind.VideoGeneration => "مدل تولید ویدئو",
        AiModelKind.Reranking => "مدل بازرتبه‌بندی (Rerank)",
        AiModelKind.DecisionMaking => "مدل تصمیم‌گیری",
        _ => kind.ToString()
    };
}
