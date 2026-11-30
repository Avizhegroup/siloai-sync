using System.Collections.Concurrent;
using Microsoft.Agents.AI;
using SiloAI.Application.Shared.Features;

namespace SiloAI.Agent.Chat;

/// <summary>
/// Snapshot of the RagInstruction fields consumers actually need, cached exactly as read from the
/// database (no joining, trimming or other transformation applied).
/// </summary>
public sealed record CachedRagInstruction(string Content, bool IsSystematic, DateTime CreateDateTime);

/// <summary>
/// Process-wide cache of built <see cref="AIAgent"/> instances, keyed by model, instructions,
/// and RAG-context settings. Avoids rebuilding a new ChatClient/ChatClientAgent (and, when
/// enabled, a new TextSearchProvider) on every single chat message when nothing about the
/// agent's configuration has actually changed.
///
/// Agent instances are safe to share across concurrent requests: per-conversation state lives
/// in the <c>AgentSession</c> passed explicitly to <c>RunAsync</c>, not on the agent itself.
///
/// The cache key includes the full instructions text, so it self-invalidates automatically
/// whenever RagInstructions content changes for a DocType — no explicit cache-eviction wiring
/// is required. Note: stale entries for previously-seen instruction text are not proactively
/// evicted, so this is a simple unbounded cache, not an LRU — acceptable given instruction sets
/// are edited rarely and are small in number, but worth revisiting if that assumption changes.
/// </summary>
public sealed class ChatAgentCache
{
    private readonly ConcurrentDictionary<string, AIAgent> _cache = new();

    /// <summary>
    /// Active RagInstruction rows per DocType, cached exactly as read from the database — no
    /// joining, trimming or any other transformation — so callers stay free to compose them
    /// however they need. Invalidated explicitly whenever a RagInstruction is created, updated
    /// or deleted.
    /// </summary>
    private readonly ConcurrentDictionary<int, IReadOnlyList<CachedRagInstruction>> _instructionsCache = new();

    /// <summary>
    /// Same rows, scoped by (DocType, Key). Use this when the query filters by Key: the DocType-only
    /// cache above would otherwise hand the first Key's instructions to every other Key.
    /// Dropped together with the DocType's entries by <see cref="InvalidateInstructions"/>.
    /// </summary>
    private readonly ConcurrentDictionary<(int DocType, string Key), IReadOnlyList<CachedRagInstruction>> _keyedInstructionsCache = new();

    /// <summary>
    /// Instructions as one customer sees them (its own merged over the legacy shared ones),
    /// scoped by (DocType, customer; 0 = no customer). Dropped together with the DocType's other entries by
    /// <see cref="InvalidateInstructions"/>, so editing any instruction of the DocType refreshes every customer.
    /// </summary>
    private readonly ConcurrentDictionary<(int DocType, int CustomerId), IReadOnlyList<CachedRagInstruction>> _customerInstructionsCache = new();

    /// <summary>The same, for callers that also select by Key: scoped by (DocType, Key, customer; 0 = no customer).</summary>
    private readonly ConcurrentDictionary<(int DocType, string Key, int CustomerId), IReadOnlyList<CachedRagInstruction>> _keyedCustomerInstructionsCache = new();

    public AIAgent GetOrCreate(string cacheKey, Func<AIAgent> factory)
        => _cache.GetOrAdd(cacheKey, _ => factory());

    /// <summary>
    /// Returns the cached rows for <paramref name="docType"/>, loading them through
    /// <paramref name="factory"/> on a cache miss.
    /// </summary>
    public async Task<IReadOnlyList<CachedRagInstruction>> GetOrCreateInstructionsAsync(
        int docType,
        Func<Task<IReadOnlyList<CachedRagInstruction>>> factory)
    {
        if (_instructionsCache.TryGetValue(docType, out var cached))
        {
            return cached;
        }

        var contents = await factory();

        _instructionsCache[docType] = contents;

        return contents;
    }

    /// <summary>
    /// Returns the cached rows for (<paramref name="docType"/>, <paramref name="key"/>), loading
    /// them through <paramref name="factory"/> on a cache miss. A null/blank key is its own scope.
    /// </summary>
    public async Task<IReadOnlyList<CachedRagInstruction>> GetOrCreateInstructionsAsync(
        int docType,
        string? key,
        Func<Task<IReadOnlyList<CachedRagInstruction>>> factory)
    {
        var scope = (docType, key ?? string.Empty);

        if (_keyedInstructionsCache.TryGetValue(scope, out var cached))
        {
            return cached;
        }

        var contents = await factory();

        _keyedInstructionsCache[scope] = contents;

        return contents;
    }

    /// <summary>
    /// Returns the cached rows for (<paramref name="docType"/>, <paramref name="customerId"/>),
    /// loading them through <paramref name="factory"/> on a cache miss.
    /// </summary>
    public async Task<IReadOnlyList<CachedRagInstruction>> GetOrCreateInstructionsAsync(
        int docType,
        int customerId,
        Func<Task<IReadOnlyList<CachedRagInstruction>>> factory)
    {
        var scope = (docType, customerId);

        if (_customerInstructionsCache.TryGetValue(scope, out var cached))
        {
            return cached;
        }

        var contents = await factory();

        _customerInstructionsCache[scope] = contents;

        return contents;
    }

    /// <summary>Returns the cached rows for (docType, key, customer), loading them through <paramref name="factory"/> on a miss.</summary>
    public async Task<IReadOnlyList<CachedRagInstruction>> GetOrCreateInstructionsAsync(
        int docType,
        string key,
        int customerId,
        Func<Task<IReadOnlyList<CachedRagInstruction>>> factory)
    {
        var scope = (docType, key, customerId);

        if (_keyedCustomerInstructionsCache.TryGetValue(scope, out var cached))
            return cached;

        var contents = await factory();

        _keyedCustomerInstructionsCache[scope] = contents;

        return contents;
    }

    /// <summary>
    /// Drops the cached instruction contents for a single DocType. Call this after any
    /// create/update/delete of a RagInstruction so the next read re-loads from the database.
    /// </summary>
    public void InvalidateInstructions(int docType)
    {
        _instructionsCache.TryRemove(docType, out _);

        foreach (var scope in _keyedInstructionsCache.Keys.Where(k => k.DocType == docType))
            _keyedInstructionsCache.TryRemove(scope, out _);

        foreach (var scope in _customerInstructionsCache.Keys.Where(k => k.DocType == docType))
            _customerInstructionsCache.TryRemove(scope, out _);

        foreach (var scope in _keyedCustomerInstructionsCache.Keys.Where(k => k.DocType == docType))
            _keyedCustomerInstructionsCache.TryRemove(scope, out _);
    }

    /// <summary>
    /// Drops all cached instruction contents.
    /// </summary>
    public void InvalidateAllInstructions()
    {
        _instructionsCache.Clear();
        _keyedInstructionsCache.Clear();
        _customerInstructionsCache.Clear();
        _keyedCustomerInstructionsCache.Clear();
    }

    public static string BuildKey(
        string? modelName,
        string instructions,
        bool includeAutoRagContext,
        RagDocType? ragDocType,
        string? ragKey,
        bool includeSearchTool = false)
        => $"{modelName}|{includeAutoRagContext}|{ragDocType}|{ragKey}|{includeSearchTool}|{instructions}";
}
