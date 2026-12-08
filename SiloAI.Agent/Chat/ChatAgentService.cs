using System.ClientModel;
using System.Text.Json;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Agents.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using SiloAI.Agent.Rag;
using SiloAI.Application.Shared.Contracts.AiModels;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace SiloAI.Agent.Chat;
public class ChatAgentService(
    IOptions<OpenAIOptions> options,
    RagContextProviderFactory ragContextProviderFactory,
    RagSearchToolFactory ragSearchToolFactory,
    AiCostCalculator costCalculator,
    AiApiContext context,
    ChatAgentCache agentCache)
{
    private AIAgent writer;

    /// <summary>
    /// Identifier of the model actually in use for the current <see cref="writer"/> agent, set by
    /// <see cref="InitChatAgentWithInstructions"/>. Used by <see cref="AiCostCalculator"/> so the
    /// legacy informational PriceUsage figure prices the model that was really called, instead of
    /// a fixed config value.
    /// </summary>
    private string? activeModelIdentifier;

    public async Task InitChatAgent(ResolvedAiModel model, List<RagDocType>? promptKeys = null)
    {
        var instructions = await LoadInstructionsAsync(promptKeys);

        InitChatAgentWithInstructions(instructions, model);
    }

    /// <summary>
    /// Builds (or reuses a cached) underlying agent.
    /// </summary>
    /// <param name="model">
    /// The model to call, resolved by the caller via <c>IAiModelResolver</c> for the relevant
    /// customer + feature. ChatAgentService is chat-only: the model must support plain text
    /// input and text output. Use <c>SiloAI.Agent.Tasks.AgentFileTaskService</c> instead for
    /// file-input tasks (OCR, document extraction, etc.).
    /// </param>
    /// <param name="includeAutoRagContext">
    /// When true (default), the agent automatically retrieves and injects RAG context before
    /// every model call via <see cref="RagContextProviderFactory"/>. Set this to false when the
    /// caller already performs its own, correctly-filtered retrieval and augments the message
    /// itself (e.g. <c>RagChatSendHandler</c>) — leaving this on in that case causes a second,
    /// unfiltered retrieval pass and duplicate chunk content in the prompt.
    /// </param>
    /// <param name="ragDocType">
    /// DocType filter passed through to the auto context provider (when
    /// <paramref name="includeAutoRagContext"/> is true) and/or the on-demand search tool (when
    /// <paramref name="includeSearchTool"/> is true).
    /// </param>
    /// <param name="ragKey">
    /// Key filter passed through to the auto context provider and/or the on-demand search tool,
    /// same conditions as <paramref name="ragDocType"/>.
    /// </param>
    /// <param name="includeSearchTool">
    /// When true, gives the agent a callable "search_knowledge_base" tool (see
    /// <see cref="RagSearchToolFactory"/>) scoped to <paramref name="ragDocType"/>/
    /// <paramref name="ragKey"/>, so it can search again with a refined query on its own — e.g.
    /// when the context it already has (whether from auto-RAG-context or from a caller's own
    /// up-front retrieval) doesn't answer the question. Independent of
    /// <paramref name="includeAutoRagContext"/>: a caller can do its own up-front retrieval
    /// (passing includeAutoRagContext: false) and still opt into this tool for follow-up
    /// searches, which is how RagChatSendHandler uses it.
    /// </param>
    public void InitChatAgentWithInstructions(
        string instructions,
        ResolvedAiModel model,
        bool includeAutoRagContext = true,
        RagDocType? ragDocType = null,
        string? ragKey = null,
        bool includeSearchTool = false)
    {
        if (!model.SupportsTextInput || !model.SupportsTextOutput)
            throw new InvalidOperationException(
                $"Model '{model.Identifier}' does not support text input/output and cannot be " +
                "used with ChatAgentService. Use SiloAI.Agent.Tasks.AgentFileTaskService for " +
                "file-input tasks instead.");

        activeModelIdentifier = model.Identifier;

        var cacheKey = ChatAgentCache.BuildKey(
            model.Identifier, instructions, includeAutoRagContext, ragDocType, ragKey, includeSearchTool);

        writer = agentCache.GetOrCreate(cacheKey, () =>
        {
            // UseFunctionInvocation wires up the automatic call-tool -> run it -> feed the
            // result back to the model loop. It is a no-op when ChatOptions.Tools is empty, so
            // this is safe to apply unconditionally rather than only when a search tool is
            // requested.
            var chatClient = new ChatClient(model.Identifier,
                new ApiKeyCredential(options.Value.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(options.Value.Endpoint) })
                .AsIChatClient()
                .AsBuilder()
                .UseFunctionInvocation()
                // Innermost: swaps in the retrieval-augmented text for the current turn only, so
                // the saved history keeps the plain question (see TurnMessageSubstitution).
                .Use(inner => new TurnMessageSubstitutingChatClient(inner))
                .Build();

            var contextProviders = includeAutoRagContext
                ? new[] { ragContextProviderFactory.Create(docType: ragDocType, key: ragKey) }
                : Array.Empty<AIContextProvider>();

            var tools = includeSearchTool
                ? new List<AITool> { ragSearchToolFactory.Create(docType: ragDocType, key: ragKey) }
                : null;

            return new ChatClientAgent(chatClient, new ChatClientAgentOptions
            {
                ChatOptions = new()
                {
                    Instructions = instructions,
                    Tools = tools
                },
                AIContextProviders = contextProviders
            });
        });
    }

    public async Task<CopilotMessageDto> SendRequestAndGetResponse(CopilotMessageRequest query)
    {
        var response = await writer.RunAsync(query.Text);

        return new()
        {
            ResponseText = response?.ToString()
        };
    }

    public async Task<ChatAgentResponse> SendWithAgentSessionAsync(
        string? sessionJson, CopilotMessageRequest query, CancellationToken cancellationToken = default,
        string? modelText = null, IReadOnlyList<AIContent>? modelExtraContents = null)
    {
        AgentSession session;

        if (sessionJson.HasValue())
        {
            var jsonElement = JsonSerializer.Deserialize<JsonElement>(sessionJson);

            session = await writer.DeserializeSessionAsync(jsonElement);
        }
        else
        {
            session = await writer.CreateSessionAsync();
        }

        var messages = new List<ChatMessage>
        {
            new(ChatRole.User, query.Text)
        };

        // query.Text is what the conversation history stores. When the caller augmented the message
        // for this turn (retrieved chunks), modelText is what the model sees now — the history
        // keeps only query.Text, so older turns don't carry their chunks forever.
        // modelExtraContents (images / PDFs sent with this turn) are likewise shown to the model for
        // this turn only and never stored in the session.
        var hasExtras = modelExtraContents is { Count: > 0 };

        using var substitution = hasExtras || (modelText is not null && !string.Equals(modelText, query.Text, StringComparison.Ordinal))
            ? TurnMessageSubstitution.Begin(query.Text, modelText ?? query.Text, modelExtraContents)
            : null;

        var result = await writer.RunAsync(messages, session);

        string responseText = result?.ToString();

        var tokenUsage = new ChatTokenUsageDto
        {
            InputTokenCount = result?.Usage?.InputTokenCount ?? 0,
            OutputTokenCount = result?.Usage?.OutputTokenCount ?? 0,
            CachedInputTokenCount = result?.Usage?.CachedInputTokenCount ?? 0,
            TotalTokenCount = result?.Usage?.TotalTokenCount ?? 0
        };

        var priceUsage = await costCalculator.CalculateAsync(tokenUsage, activeModelIdentifier, cancellationToken);

        var serializedElement = await writer.SerializeSessionAsync(session);

        string serializedSession = serializedElement.GetRawText();

        return new ChatAgentResponse
        {
            Response = new CopilotMessageDto
            {
                ResponseText = responseText
            },
            SerializedSession = serializedSession,                                                                                                                                                                                                                                                                         
            TokenUsage = tokenUsage,
            PriceUsage = priceUsage
        };
    }

    public async Task<AgentSession> CreateNewSessionAsync()
    {
        return await writer.CreateSessionAsync();
    }

    public async Task<string> SerializeSessionAsync(AgentSession session)
    {
        var serializedElement = await writer.SerializeSessionAsync(session);
        return serializedElement.GetRawText();
    }

    private async Task<string> LoadInstructionsAsync(List<RagDocType>? promptKeys = null)
    {
        if (promptKeys is null || promptKeys.Count == 0)
        {
            return string.Empty;
        }

        var contents = new List<string>();

        foreach (var docType in promptKeys.Distinct())
        {
            var docTypeValue = (int)docType;

            var cachedInstructions = await agentCache.GetOrCreateInstructionsAsync(docTypeValue, async () =>
                (IReadOnlyList<CachedRagInstruction>)await context.RagInstructions
                    .Where(p => p.DocType == docTypeValue && p.IsActive)
                    .AsNoTracking()
                    .Select(p => new CachedRagInstruction(p.Content, p.IsSystematic, p.CreateDateTime))
                    .ToListAsync());
             
            contents.AddRange(cachedInstructions.Select(i => i.Content));
        }

        return string.Join(Environment.NewLine, contents);
    }
}
