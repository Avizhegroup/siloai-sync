using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using SiloAI.Application.Shared.Contracts.AiModels;
using System.ClientModel;
using ChatMessage = Microsoft.Extensions.AI.ChatMessage;

namespace SiloAI.Agent.Rag;

/// <summary>
/// Runs the reranking prompt on the assigned model through the Microsoft Agent Framework
/// (<see cref="ChatClientAgent"/>) over the OpenAI SDK's <see cref="ChatClient"/> — the same stack the
/// chat and image-analysis agents use, against the same gateway and key.
/// </summary>
public sealed class MafRerankInvoker(IOptions<OpenAIOptions> options) : IRerankInvoker
{
    public async Task<RerankInvocation> InvokeAsync(
        ResolvedAiModel model, string instructions, string userMessage, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.Endpoint))
            throw new InvalidOperationException("OpenAI:ApiKey and OpenAI:Endpoint must be configured.");

        var chatClient = new ChatClient(
                model.Identifier,
                new ApiKeyCredential(settings.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(settings.Endpoint) })
            .AsIChatClient();

        // A single-shot judge: no tools, no memory, no session. The instructions travel once through
        // ChatOptions.Instructions, the passages through the user message.
        var agent = new ChatClientAgent(chatClient, new ChatClientAgentOptions
        {
            ChatOptions = new()
            {
                Instructions = instructions
            }
        });

        var response = await agent.RunAsync(
            new List<ChatMessage> { new(ChatRole.User, userMessage) },
            cancellationToken: cancellationToken);

        return new RerankInvocation(
            response?.ToString()?.Trim() ?? string.Empty,
            response?.Usage?.InputTokenCount ?? 0,
            response?.Usage?.CachedInputTokenCount ?? 0,
            response?.Usage?.OutputTokenCount ?? 0);
    }
}
