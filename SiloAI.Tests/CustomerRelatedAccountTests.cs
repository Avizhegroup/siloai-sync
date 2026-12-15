using System.Security.Claims;
using SiloAI.Agent.Chat;
using SiloAI.Application.Api.Features;
using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Contracts.Customers;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// Customer-owned RAG data and customer related accounts. The rules are pure on purpose, so every
/// branch that decides "whose data is this?" is tested without a database.
/// </summary>
public class CustomerRelatedAccountTests
{
    private static void AssertSeq<T>(IEnumerable<T> expected, IEnumerable<T> actual)
        => Assert.True(
            expected.SequenceEqual(actual),
            $"Expected [{string.Join(", ", expected)}] but got [{string.Join(", ", actual)}]");

    private static ClaimsPrincipal Principal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, "test", ClaimTypes.Name, ClaimTypes.Role));

    private static readonly Guid Acct1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Acct2 = Guid.Parse("22222222-2222-2222-2222-222222222222");

    // ---------- the platform's own id ----------

    [Theory]
    [InlineData("user-1042")]
    [InlineData("a")]
    [InlineData("User_1:alpha@example.com")]
    [InlineData("  padded  ")]
    [InlineData("global")]
    public void Valid_related_account_ids_are_accepted(string id) => Assert.Null(RelatedAccountExternalId.Validate(id));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("has space")]
    [InlineData("slash/inside")]
    [InlineData("quote\"")]
    public void Invalid_related_account_ids_are_rejected(string? id) => Assert.NotNull(RelatedAccountExternalId.Validate(id));

    [Fact]
    public void An_id_longer_than_the_column_is_rejected()
    {
        Assert.Null(RelatedAccountExternalId.Validate(new string('a', CustomerRelatedAccountDefaults.ExternalIdMaxLength)));
        Assert.NotNull(RelatedAccountExternalId.Validate(new string('a', CustomerRelatedAccountDefaults.ExternalIdMaxLength + 1)));
    }

    [Fact]
    public void Normalize_trims_and_never_returns_null()
    {
        Assert.Equal("abc", RelatedAccountExternalId.Normalize("  abc "));
        Assert.Equal(string.Empty, RelatedAccountExternalId.Normalize(null));
    }

    // ---------- which customer / related account a request is for ----------

    [Fact]
    public void An_api_key_without_the_header_works_on_its_customer_only()
    {
        var plan = RelatedAccountResolutionRules.Decide(new CallerKey(1, 5), null, null);

        Assert.Equal(RelatedAccountResolutionKind.None, plan.Kind);
        Assert.Equal(5, plan.CustomerId);
    }

    [Fact]
    public void An_api_key_with_the_header_looks_the_account_up_inside_its_own_customer()
    {
        var plan = RelatedAccountResolutionRules.Decide(new CallerKey(1, 5), null, " user-1 ");

        Assert.Equal(RelatedAccountResolutionKind.ByExternalId, plan.Kind);
        Assert.Equal(5, plan.CustomerId);
        Assert.Equal("user-1", plan.ExternalId);
    }

    [Fact]
    public void An_api_key_can_never_choose_its_customer_with_the_admin_header()
    {
        var plan = RelatedAccountResolutionRules.Decide(new CallerKey(1, 5), "99", "user-1");

        Assert.Equal(5, plan.CustomerId);

        var noAccount = RelatedAccountResolutionRules.Decide(new CallerKey(1, 5), "99", null);

        Assert.Equal(RelatedAccountResolutionKind.None, noAccount.Kind);
        Assert.Equal(5, noAccount.CustomerId);
    }

    [Fact]
    public void An_api_key_without_a_customer_cannot_use_related_accounts()
    {
        var plan = RelatedAccountResolutionRules.Decide(new CallerKey(1, null), null, "user-1");

        Assert.Equal(RelatedAccountResolutionKind.Reject, plan.Kind);
        Assert.Equal(400, plan.ErrorStatus);
    }

    [Theory]
    [InlineData("bad id")]
    [InlineData("a/b")]
    public void An_invalid_account_header_is_a_bad_request(string header)
    {
        Assert.Equal(RelatedAccountResolutionKind.Reject, RelatedAccountResolutionRules.Decide(new CallerKey(1, 5), null, header).Kind);
        Assert.Equal(RelatedAccountResolutionKind.Reject, RelatedAccountResolutionRules.Decide(null, "5", header).Kind);
    }

    [Fact]
    public void An_admin_with_no_headers_has_no_customer_and_no_account()
    {
        var plan = RelatedAccountResolutionRules.Decide(null, null, null);

        Assert.Equal(RelatedAccountResolutionKind.None, plan.Kind);
        Assert.Null(plan.CustomerId);
    }

    [Fact]
    public void An_admin_can_pick_a_customer()
    {
        var plan = RelatedAccountResolutionRules.Decide(null, " 7 ", null);

        Assert.Equal(RelatedAccountResolutionKind.None, plan.Kind);
        Assert.Equal(7, plan.CustomerId);
    }

    [Fact]
    public void An_admin_can_pick_a_customer_and_a_related_account()
    {
        var plan = RelatedAccountResolutionRules.Decide(null, "7", "user-9");

        Assert.Equal(RelatedAccountResolutionKind.ByExternalId, plan.Kind);
        Assert.Equal(7, plan.CustomerId);
        Assert.Equal("user-9", plan.ExternalId);
    }

    [Fact]
    public void An_admin_account_header_needs_a_customer()
    {
        var plan = RelatedAccountResolutionRules.Decide(null, null, "user-9");

        Assert.Equal(RelatedAccountResolutionKind.Reject, plan.Kind);
        Assert.Equal(400, plan.ErrorStatus);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("1.5")]
    public void An_admin_customer_header_must_be_a_customer_id(string header)
        => Assert.Equal(RelatedAccountResolutionKind.Reject, RelatedAccountResolutionRules.Decide(null, header, null).Kind);

    // ---------- key claims ----------

    [Fact]
    public void A_principal_that_is_not_an_api_key_has_no_key_facts()
    {
        Assert.Null(CallerKey.FromClaims(Principal(new Claim(ClaimTypes.NameIdentifier, "7"))));
        Assert.Null(CallerKey.FromClaims(null));
    }

    [Fact]
    public void Key_facts_are_read_from_claims()
    {
        var key = CallerKey.FromClaims(Principal(new Claim(RelatedAccountClaims.KeyId, "12"), new Claim("CustomerId", "5")));

        Assert.Equal(new CallerKey(12, 5), key);
        Assert.Equal(new CallerKey(12, null), CallerKey.FromClaims(Principal(new Claim(RelatedAccountClaims.KeyId, "12"))));
    }

    // ---------- identity ----------

    [Fact]
    public void A_customer_without_an_account_keeps_the_old_owner_key_and_works_on_its_own_customer()
    {
        var caller = CallerIdentity.FromClaims(Principal(new Claim("CustomerId", "42"), new Claim(ClaimTypes.Name, "acme")));

        Assert.Equal("customer:42", caller.OwnerId);
        Assert.Equal(42, caller.DataCustomerId);
        Assert.Null(caller.RelatedAccountId);
        Assert.False(caller.IsAdmin);
    }

    [Fact]
    public void A_related_account_makes_the_conversation_owner_per_customer_and_account()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "42"),
            new Claim(RelatedAccountClaims.ResolvedRelatedAccountId, Acct1.ToString())));

        Assert.Equal(Acct1, caller.RelatedAccountId);
        Assert.Equal($"customer:42:acct:{Acct1:N}", caller.OwnerId);
    }

    [Fact]
    public void Two_accounts_of_one_customer_never_share_a_conversation_owner()
    {
        string Owner(Guid id) => CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "42"),
            new Claim(RelatedAccountClaims.ResolvedRelatedAccountId, id.ToString()))).OwnerId;

        Assert.NotEqual(Owner(Acct1), Owner(Acct2));
    }

    [Fact]
    public void An_admin_works_on_the_customer_they_picked_and_stays_an_admin()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Name, "admin"),
            new Claim(RelatedAccountClaims.SelectedCustomerId, "9"),
            new Claim(RelatedAccountClaims.ResolvedRelatedAccountId, Acct1.ToString())));

        Assert.True(caller.IsAdmin);
        Assert.Null(caller.CustomerId);
        Assert.Equal(9, caller.DataCustomerId);
        Assert.Equal(Acct1, caller.RelatedAccountId);
        Assert.Equal("user:7", caller.OwnerId);
    }

    [Fact]
    public void An_admin_who_picked_nothing_has_no_data_customer()
    {
        var caller = CallerIdentity.FromClaims(Principal(new Claim(ClaimTypes.NameIdentifier, "7"), new Claim(ClaimTypes.Name, "admin")));

        Assert.True(caller.IsAdmin);
        Assert.Null(caller.DataCustomerId);
    }

    [Fact]
    public void An_api_key_ignores_a_selected_customer_claim()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim(RelatedAccountClaims.KeyId, "3"),
            new Claim("CustomerId", "42"),
            new Claim(RelatedAccountClaims.SelectedCustomerId, "9")));

        Assert.Equal(42, caller.DataCustomerId);
        Assert.False(caller.IsAdmin);
    }

    [Fact]
    public void An_api_key_without_a_customer_is_not_an_admin_and_has_no_data_customer()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim(RelatedAccountClaims.KeyId, "3"),
            new Claim(RelatedAccountClaims.SelectedCustomerId, "9")));

        Assert.False(caller.IsAdmin);
        Assert.Null(caller.DataCustomerId);
    }

    [Fact]
    public void An_empty_resolved_account_claim_means_no_account()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "1"),
            new Claim(RelatedAccountClaims.ResolvedRelatedAccountId, Guid.Empty.ToString())));

        Assert.Null(caller.RelatedAccountId);
    }

    [Fact]
    public void The_customer_context_defaults_describe_a_plain_customer_or_admin()
    {
        ICustomerContext customer = new FakeContext(5);
        ICustomerContext admin = new FakeContext(null);

        Assert.Equal(5, customer.DataCustomerId);
        Assert.False(customer.IsAdmin);
        Assert.Null(customer.RelatedAccountId);
        Assert.Equal(new DataScope(5, null, false), customer.DataScope);

        Assert.Null(admin.DataCustomerId);
        Assert.True(admin.IsAdmin);
    }

    private sealed class FakeContext(int? customerId) : ICustomerContext
    {
        public int? CustomerId => customerId;
        public string OwnerId => string.Empty;
        public string Username => string.Empty;
    }

    // ---------- who sees which RAG data (documents belong to workspaces) ----------

    // Workspace 1 holds customers 1 and 3; workspace 2 holds customer 2.
    private static readonly RagDocument W1Shared = new() { Id = Guid.NewGuid(), WorkspaceId = 1 };
    private static readonly RagDocument W1Acct1 = new() { Id = Guid.NewGuid(), WorkspaceId = 1, RelatedAccountId = Acct1 };
    private static readonly RagDocument W1Acct2 = new() { Id = Guid.NewGuid(), WorkspaceId = 1, RelatedAccountId = Acct2 };
    private static readonly RagDocument W2Shared = new() { Id = Guid.NewGuid(), WorkspaceId = 2 };

    private static readonly RagDocument[] AllDocs = [W1Shared, W1Acct1, W1Acct2, W2Shared];

    private static List<RagDocument> Manageable(DataScope scope) => AllDocs.AsQueryable().Where(scope.ManageableDocuments()).ToList();
    private static List<RagDocument> Searchable(DataScope scope) => AllDocs.AsQueryable().Where(scope.SearchableDocuments()).ToList();

    [Fact]
    public void A_customer_manages_the_shared_documents_of_its_workspace()
        => AssertSeq([W1Shared], Manageable(new DataScope(1, null, false, 1)));

    [Fact]
    public void Customers_of_one_workspace_share_its_documents()
    {
        AssertSeq([W1Shared], Manageable(new DataScope(3, null, false, 1)));
        AssertSeq([W1Shared], Searchable(new DataScope(3, null, false, 1)));
    }

    [Fact]
    public void A_related_account_manages_only_its_own_documents()
    {
        AssertSeq([W1Acct1], Manageable(new DataScope(1, Acct1, false, 1)));
        AssertSeq([W1Acct2], Manageable(new DataScope(1, Acct2, false, 1)));
    }

    [Fact]
    public void A_customer_never_manages_another_workspaces_documents()
    {
        Assert.DoesNotContain(W2Shared, Manageable(new DataScope(1, null, false, 1)));
        AssertSeq([W2Shared], Manageable(new DataScope(2, null, false, 2)));
    }

    [Fact]
    public void A_key_without_a_workspace_manages_nothing()
        => Assert.Empty(Manageable(new DataScope(null, null, false)));

    [Fact]
    public void An_admin_manages_every_document()
    {
        AssertSeq(AllDocs, Manageable(new DataScope(null, null, true)));
        AssertSeq(AllDocs, Manageable(new DataScope(1, Acct1, true, 1)));
    }

    [Fact]
    public void Chat_retrieval_sees_the_shared_documents_of_the_callers_workspace()
        => AssertSeq([W1Shared], Searchable(new DataScope(1, null, false, 1)));

    [Fact]
    public void Chat_retrieval_adds_only_the_callers_own_account_documents()
    {
        AssertSeq([W1Shared, W1Acct1], Searchable(new DataScope(1, Acct1, false, 1)));
        AssertSeq([W1Shared, W1Acct2], Searchable(new DataScope(1, Acct2, false, 1)));
    }

    [Fact]
    public void Chat_retrieval_never_crosses_workspaces()
    {
        AssertSeq([W2Shared], Searchable(new DataScope(2, null, false, 2)));
        Assert.Empty(Searchable(new DataScope(null, null, false)));
        Assert.Empty(Searchable(new DataScope(null, null, true)));
    }

    [Fact]
    public void An_account_of_another_workspace_gets_no_access_through_its_id()
        => AssertSeq([W2Shared], Searchable(new DataScope(2, Acct1, false, 2)));

    private static RagDocumentChunk Chunk(int workspace, Guid account, Guid? documentId = null)
        => new() { Id = Guid.NewGuid(), DocumentId = documentId ?? Guid.NewGuid(), WorkspaceId = workspace, RelatedAccountId = account };

    [Fact]
    public void Vector_chunks_are_filtered_with_the_same_rules()
    {
        var w1Shared = Chunk(1, Guid.Empty);
        var w1Acct1 = Chunk(1, Acct1);
        var w1Acct2 = Chunk(1, Acct2);
        var w2Shared = Chunk(2, Guid.Empty);
        var all = new[] { w1Shared, w1Acct1, w1Acct2, w2Shared };

        List<RagDocumentChunk> Run(DataScope s) => all.AsQueryable().Where(s.SearchableChunks()).ToList();

        AssertSeq([w1Shared], Run(new DataScope(1, null, false, 1)));
        AssertSeq([w1Shared, w1Acct1], Run(new DataScope(1, Acct1, false, 1)));
        AssertSeq([w2Shared], Run(new DataScope(2, null, false, 2)));
        Assert.Empty(Run(new DataScope(null, null, false)));
    }

    [Fact]
    public void Vector_chunks_can_also_be_limited_to_a_list_of_documents()
    {
        var wanted = Guid.NewGuid();
        var inList = Chunk(1, Guid.Empty, wanted);
        var notInList = Chunk(1, Guid.Empty);
        var otherWorkspaceInList = Chunk(2, Guid.Empty, wanted);

        var result = new[] { inList, notInList, otherWorkspaceInList }
            .AsQueryable()
            .Where(new DataScope(1, null, false, 1).SearchableChunks([wanted]))
            .ToList();

        AssertSeq([inList], result);
    }

    [Fact]
    public void The_chunk_account_key_uses_an_empty_guid_for_none()
    {
        Assert.Equal(Guid.Empty, CustomerRelatedAccountDefaults.ChunkAccountKey(null));
        Assert.Equal(Acct1, CustomerRelatedAccountDefaults.ChunkAccountKey(Acct1));
    }

    [Fact]
    public void A_customer_writes_to_its_own_workspace_and_an_admin_chooses_one()
    {
        Assert.Equal(1, new DataScope(5, null, false, 1).RequireWorkspaceForWrite());
        Assert.Equal(1, new DataScope(5, null, false, 1).RequireWorkspaceForWrite(1));
        Assert.Equal(7, new DataScope(null, null, true).RequireWorkspaceForWrite(7));
        Assert.Equal(1, new DataScope(5, null, true, 1).RequireWorkspaceForWrite());

        Assert.Throws<BadRequestException>(() => { _ = new DataScope(5, null, false, 1).RequireWorkspaceForWrite(2); });
        Assert.Throws<BadRequestException>(() => { _ = new DataScope(null, null, false).RequireWorkspaceForWrite(); });
        Assert.Throws<BadRequestException>(() => { _ = new DataScope(null, null, true).RequireWorkspaceForWrite(); });
    }

    [Fact]
    public void A_customer_specific_row_still_needs_a_customer()
    {
        Assert.Equal(5, new DataScope(5, null, false, 1).RequireCustomerForWrite());
        Assert.Equal(5, new DataScope(5, Acct1, true, 1).RequireCustomerForWrite());

        Assert.Throws<BadRequestException>(() => { _ = new DataScope(null, null, true).RequireCustomerForWrite(); });
        Assert.Throws<BadRequestException>(() => { _ = new DataScope(null, null, false).RequireCustomerForWrite(); });
    }

    // ---------- instructions belong to a workspace and optionally to one customer ----------

    private static readonly RagInstruction W1Wide = new() { WorkspaceId = 1, CustomerId = null };
    private static readonly RagInstruction W1ForCustomer1 = new() { WorkspaceId = 1, CustomerId = 1 };
    private static readonly RagInstruction W1ForCustomer3 = new() { WorkspaceId = 1, CustomerId = 3 };
    private static readonly RagInstruction W2Wide = new() { WorkspaceId = 2, CustomerId = null };
    private static readonly RagInstruction W2ForCustomer2 = new() { WorkspaceId = 2, CustomerId = 2 };
    private static readonly RagInstruction[] AllInstructions = [W1Wide, W1ForCustomer1, W1ForCustomer3, W2Wide, W2ForCustomer2];

    private static List<RagInstruction> Applicable(DataScope scope) => AllInstructions.AsQueryable().Where(scope.ApplicableInstructions()).ToList();

    [Fact]
    public void A_customer_manages_only_the_instructions_limited_to_it_whatever_the_account()
    {
        AssertSeq([W1ForCustomer1], AllInstructions.AsQueryable().Where(new DataScope(1, null, false, 1).ManageableInstructions()).ToList());
        AssertSeq([W1ForCustomer1], AllInstructions.AsQueryable().Where(new DataScope(1, Acct1, false, 1).ManageableInstructions()).ToList());
    }

    [Fact]
    public void An_admin_manages_every_instruction()
    {
        AssertSeq(AllInstructions, AllInstructions.AsQueryable().Where(new DataScope(null, null, true).ManageableInstructions()).ToList());
        AssertSeq(AllInstructions, AllInstructions.AsQueryable().Where(new DataScope(2, null, true, 2).ManageableInstructions()).ToList());
    }

    [Fact]
    public void Chats_apply_the_workspace_wide_instructions_and_the_customers_own()
    {
        AssertSeq([W1Wide, W1ForCustomer1], Applicable(new DataScope(1, Acct2, false, 1)));
        AssertSeq([W1Wide, W1ForCustomer3], Applicable(new DataScope(3, null, false, 1)));
        AssertSeq([W2Wide, W2ForCustomer2], Applicable(new DataScope(2, null, false, 2)));
    }

    [Fact]
    public void An_instruction_limited_to_one_customer_never_applies_to_a_sibling_customer()
    {
        Assert.DoesNotContain(W1ForCustomer3, Applicable(new DataScope(1, null, false, 1)));
        Assert.DoesNotContain(W1ForCustomer1, Applicable(new DataScope(3, null, false, 1)));
    }

    [Fact]
    public void A_workspace_wide_instruction_applies_to_every_customer_of_the_workspace_only()
    {
        Assert.Contains(W1Wide, Applicable(new DataScope(1, null, false, 1)));
        Assert.Contains(W1Wide, Applicable(new DataScope(3, null, false, 1)));
        Assert.DoesNotContain(W1Wide, Applicable(new DataScope(2, null, false, 2)));
    }

    [Fact]
    public void A_chat_without_a_customer_gets_no_instructions()
    {
        Assert.Empty(Applicable(new DataScope(null, null, false)));
        Assert.Empty(Applicable(new DataScope(null, null, true)));
    }

    private static CachedRagInstruction Instr(string text, bool systematic, int minute)
        => new(text, systematic, new DateTime(2026, 1, 1, 0, minute, 0));

    [Fact]
    public void A_customer_without_instructions_gets_the_shared_ones()
    {
        var merged = RagInstructionSelection.Merge([Instr("s-tone", false, 1), Instr("s-template", true, 2)], []);

        AssertSeq(["s-tone", "s-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Customer_instructions_replace_the_shared_ones_of_the_same_kind_only()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("s-tone", false, 1), Instr("s-template", true, 2)],
            [Instr("c-tone", false, 3)]);

        AssertSeq(["c-tone", "s-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void A_customer_can_override_both_kinds()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("s-tone", false, 1), Instr("s-template", true, 2)],
            [Instr("c-tone", false, 3), Instr("c-template", true, 4)]);

        AssertSeq(["c-tone", "c-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Merged_instructions_are_ordered_by_creation_time_within_each_kind()
    {
        var merged = RagInstructionSelection.Merge([Instr("b", false, 5), Instr("a", false, 1), Instr("template", true, 3)], []);

        AssertSeq(["a", "b", "template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Merge_by_creation_keeps_one_order_for_callers_that_never_separated_kinds()
    {
        var merged = RagInstructionSelection.MergeByCreation(
            [Instr("s-1", false, 1), Instr("s-sys", true, 2), Instr("s-3", false, 3)], []);

        AssertSeq(["s-1", "s-sys", "s-3"], merged.Select(m => m.Content));

        var overridden = RagInstructionSelection.MergeByCreation(
            [Instr("s-1", false, 1), Instr("s-sys", true, 2)], [Instr("c-1", false, 3)]);

        AssertSeq(["s-sys", "c-1"], overridden.Select(m => m.Content));
    }

    // ---------- conversations ----------

    [Fact]
    public void An_admin_may_continue_any_conversation()
        => Assert.True(ChatSessionAccess.MayContinue(true, Acct1, Acct2, "a", "b"));

    [Fact]
    public void A_customer_without_an_account_continues_only_conversations_without_one()
    {
        Assert.True(ChatSessionAccess.MayContinue(false, null, null, "customer:1", "owner:customer:1"));
        Assert.False(ChatSessionAccess.MayContinue(false, null, Acct1, "customer:1", "customer:1"));
    }

    [Fact]
    public void A_related_account_continues_only_its_own_conversations()
    {
        Assert.True(ChatSessionAccess.MayContinue(false, Acct1, Acct1, "x", "x"));
        Assert.False(ChatSessionAccess.MayContinue(false, Acct1, Acct2, "x", "x"));
        Assert.False(ChatSessionAccess.MayContinue(false, Acct1, null, "x", "x"));
        Assert.False(ChatSessionAccess.MayContinue(false, Acct1, Acct1, "x", "y"));
    }

    // ---------- model defaults ----------

    [Fact]
    public void New_documents_chunks_instructions_and_usage_have_no_owner_until_one_is_set()
    {
        Assert.Equal(0, new RagDocument().WorkspaceId);
        Assert.Null(new RagDocument().RelatedAccountId);
        Assert.Equal(0, new RagDocumentChunk().WorkspaceId);
        Assert.Equal(Guid.Empty, new RagDocumentChunk().RelatedAccountId);
        Assert.Equal(0, new RagInstruction().WorkspaceId);
        Assert.Null(new RagInstruction().CustomerId);
        Assert.Null(new AiChatSession().RelatedAccountId);
        Assert.Null(new UsageRecord().RelatedAccountId);
    }

    [Fact]
    public void Api_key_secrets_are_prefixed_unique_and_stored_only_as_a_hash()
    {
        var (plain1, hash1) = ApiKeySecret.Generate();
        var (plain2, _) = ApiKeySecret.Generate();

        Assert.StartsWith("sai_", plain1);
        Assert.NotEqual(plain1, plain2);
        Assert.NotEqual(plain1, hash1);
        Assert.Equal(hash1, ApiKeySecret.Hash(plain1));
        Assert.Equal(64, hash1.Length);
    }
}
