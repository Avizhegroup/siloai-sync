using SiloAI.Agent.Chat;
using Xunit;

namespace SiloAI.Tests;

public class ChatAgentCacheTests
{
    private static Func<Task<IReadOnlyList<CachedRagInstruction>>> Rows(string content, Action? onLoad = null) => () =>
    {
        onLoad?.Invoke();
        return Task.FromResult<IReadOnlyList<CachedRagInstruction>>([new CachedRagInstruction(content, false, DateTime.UnixEpoch)]);
    };

    [Fact]
    public async Task Different_keys_of_the_same_DocType_get_their_own_instructions()
    {
        var cache = new ChatAgentCache();

        var a = await cache.GetOrCreateInstructionsAsync(2, "ocr", Rows("extract text"));
        var b = await cache.GetOrCreateInstructionsAsync(2, "analyze", Rows("analyze the image"));

        Assert.Equal("extract text", Assert.Single(a).Content);
        Assert.Equal("analyze the image", Assert.Single(b).Content);
    }

    [Fact]
    public async Task A_key_is_loaded_once_until_invalidated()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(6, "k", Rows("v1", () => loads++));
        await cache.GetOrCreateInstructionsAsync(6, "k", Rows("v1", () => loads++));
        Assert.Equal(1, loads);

        cache.InvalidateInstructions(6);

        var reloaded = await cache.GetOrCreateInstructionsAsync(6, "k", Rows("v2", () => loads++));
        Assert.Equal(2, loads);
        Assert.Equal("v2", Assert.Single(reloaded).Content);
    }

    [Fact]
    public async Task Invalidating_one_DocType_leaves_other_DocTypes_cached()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(2, "k", Rows("ocr", () => loads++));
        await cache.GetOrCreateInstructionsAsync(6, "k", Rows("analysis", () => loads++));

        cache.InvalidateInstructions(6);

        await cache.GetOrCreateInstructionsAsync(2, "k", Rows("ocr", () => loads++));
        Assert.Equal(2, loads); // DocType 2 was still cached
    }

    [Fact]
    public async Task Null_and_empty_key_share_one_scope()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(6, null, Rows("x", () => loads++));
        await cache.GetOrCreateInstructionsAsync(6, "", Rows("x", () => loads++));

        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task InvalidateAll_clears_keyed_entries()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(6, "k", Rows("x", () => loads++));
        cache.InvalidateAllInstructions();
        await cache.GetOrCreateInstructionsAsync(6, "k", Rows("x", () => loads++));

        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task The_DocType_only_cache_is_unchanged()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(0, Rows("chat", () => loads++));
        await cache.GetOrCreateInstructionsAsync(0, Rows("chat", () => loads++));

        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task Each_customer_gets_its_own_instructions_for_a_DocType()
    {
        var cache = new ChatAgentCache();

        var customer1 = await cache.GetOrCreateInstructionsAsync(0, 1, Rows("customer one"));
        var customer2 = await cache.GetOrCreateInstructionsAsync(0, 2, Rows("customer two"));
        var none = await cache.GetOrCreateInstructionsAsync(0, 0, Rows("shared"));

        Assert.Equal("customer one", Assert.Single(customer1).Content);
        Assert.Equal("customer two", Assert.Single(customer2).Content);
        Assert.Equal("shared", Assert.Single(none).Content);
    }

    [Fact]
    public async Task Customer_instructions_are_loaded_once_until_the_DocType_is_invalidated()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        await cache.GetOrCreateInstructionsAsync(3, 7, Rows("x", () => loads++));
        await cache.GetOrCreateInstructionsAsync(3, 7, Rows("x", () => loads++));
        Assert.Equal(1, loads);

        // Editing any instruction of the DocType refreshes every customer's cached copy...
        cache.InvalidateInstructions(3);
        await cache.GetOrCreateInstructionsAsync(3, 7, Rows("x", () => loads++));
        Assert.Equal(2, loads);

        // ...but not other DocTypes.
        await cache.GetOrCreateInstructionsAsync(4, 7, Rows("y", () => loads++));
        cache.InvalidateInstructions(3);
        await cache.GetOrCreateInstructionsAsync(4, 7, Rows("y", () => loads++));
        Assert.Equal(3, loads);
    }

    [Fact]
    public async Task Keyed_customer_instructions_are_scoped_by_key_and_customer_and_invalidated_with_the_DocType()
    {
        var cache = new ChatAgentCache();
        var loads = 0;

        var a = await cache.GetOrCreateInstructionsAsync(6, "ocr", 1, Rows("one", () => loads++));
        var b = await cache.GetOrCreateInstructionsAsync(6, "ocr", 2, Rows("two", () => loads++));
        var c = await cache.GetOrCreateInstructionsAsync(6, "analyze", 1, Rows("three", () => loads++));
        await cache.GetOrCreateInstructionsAsync(6, "ocr", 1, Rows("one", () => loads++));

        Assert.Equal("one", Assert.Single(a).Content);
        Assert.Equal("two", Assert.Single(b).Content);
        Assert.Equal("three", Assert.Single(c).Content);
        Assert.Equal(3, loads);

        cache.InvalidateInstructions(6);
        await cache.GetOrCreateInstructionsAsync(6, "ocr", 1, Rows("one", () => loads++));
        Assert.Equal(4, loads);
    }
}
