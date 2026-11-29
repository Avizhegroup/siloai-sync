using System.Security.Claims;
using SiloAI.Agent.Chat;
using SiloAI.Application.Api.Features;
using SiloAI.Application.Shared.Contracts.Customers;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// The platform (multi-tenant) rules. They are pure functions on purpose, so every branch that
/// decides "which tenant's data is this?" is tested without a database.
/// </summary>
public class PlatformWorkspaceTests
{
    private static ClaimsPrincipal Principal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, "test", ClaimTypes.Name, ClaimTypes.Role));

    private static CallerKey Key(
        ApiKeyKind kind = ApiKeyKind.Runtime,
        ApiKeyScope scope = ApiKeyScope.CustomerWide,
        int? customerId = 5,
        Guid? bound = null,
        bool autoCreate = false,
        int? rate = null)
        => new(1, kind, scope, customerId, bound, autoCreate, rate);

    // ---------- workspace external id ----------

    [Theory]
    [InlineData("user-1042")]
    [InlineData("a")]
    [InlineData("User_1:alpha@example.com")]
    [InlineData("  padded  ")]
    public void Valid_external_ids_are_accepted(string id) => Assert.Null(WorkspaceExternalId.Validate(id));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("has space")]
    [InlineData("slash/inside")]
    [InlineData("quote\"")]
    [InlineData("global")]
    [InlineData("GLOBAL")]
    public void Invalid_or_reserved_external_ids_are_rejected(string? id) => Assert.NotNull(WorkspaceExternalId.Validate(id));

    [Fact]
    public void An_external_id_longer_than_the_column_is_rejected()
    {
        Assert.Null(WorkspaceExternalId.Validate(new string('a', WorkspaceDefaults.ExternalIdMaxLength)));
        Assert.NotNull(WorkspaceExternalId.Validate(new string('a', WorkspaceDefaults.ExternalIdMaxLength + 1)));
    }

    [Fact]
    public void Normalize_trims_and_never_returns_null()
    {
        Assert.Equal("abc", WorkspaceExternalId.Normalize("  abc "));
        Assert.Equal(string.Empty, WorkspaceExternalId.Normalize(null));
    }

    // ---------- resolving the workspace ----------

    [Fact]
    public void An_admin_without_a_header_works_on_the_global_workspace()
        => Assert.Equal(WorkspaceResolutionKind.Global, WorkspaceResolutionRules.Decide(null, null).Kind);

    [Fact]
    public void An_admin_can_name_a_workspace_by_its_internal_id()
    {
        var id = Guid.NewGuid();

        var plan = WorkspaceResolutionRules.Decide(null, id.ToString());

        Assert.Equal(WorkspaceResolutionKind.ByInternalId, plan.Kind);
        Assert.Equal(id, plan.WorkspaceId);
    }

    [Fact]
    public void An_admin_header_that_is_not_a_guid_is_a_bad_request()
    {
        var plan = WorkspaceResolutionRules.Decide(null, "user-1");

        Assert.Equal(WorkspaceResolutionKind.Reject, plan.Kind);
        Assert.Equal(400, plan.ErrorStatus);
    }

    [Fact]
    public void A_legacy_key_always_gets_the_global_workspace_and_ignores_the_header()
    {
        var plan = WorkspaceResolutionRules.Decide(Key(scope: ApiKeyScope.Legacy), "someone-else");

        Assert.Equal(WorkspaceResolutionKind.Global, plan.Kind);
    }

    [Fact]
    public void A_customer_wide_key_needs_the_header()
    {
        var plan = WorkspaceResolutionRules.Decide(Key(), null);

        Assert.Equal(WorkspaceResolutionKind.Reject, plan.Kind);
        Assert.Equal(400, plan.ErrorStatus);
    }

    [Fact]
    public void A_customer_wide_key_looks_the_workspace_up_inside_its_own_customer()
    {
        var plan = WorkspaceResolutionRules.Decide(Key(customerId: 9, autoCreate: true), " user-1 ");

        Assert.Equal(WorkspaceResolutionKind.ByExternalId, plan.Kind);
        Assert.Equal("user-1", plan.ExternalId);
        Assert.Equal(9, plan.CustomerId);
        Assert.True(plan.AutoCreate);
    }

    [Fact]
    public void A_customer_wide_key_does_not_auto_create_unless_the_key_allows_it()
        => Assert.False(WorkspaceResolutionRules.Decide(Key(autoCreate: false), "u").AutoCreate);

    [Theory]
    [InlineData("bad id")]
    [InlineData("global")]
    public void A_customer_wide_key_with_an_invalid_header_is_a_bad_request(string header)
    {
        var plan = WorkspaceResolutionRules.Decide(Key(), header);

        Assert.Equal(WorkspaceResolutionKind.Reject, plan.Kind);
        Assert.Equal(400, plan.ErrorStatus);
    }

    [Fact]
    public void A_customer_wide_key_without_a_customer_is_refused()
    {
        var plan = WorkspaceResolutionRules.Decide(Key(customerId: null), "u");

        Assert.Equal(WorkspaceResolutionKind.Reject, plan.Kind);
        Assert.Equal(403, plan.ErrorStatus);
    }

    [Fact]
    public void A_bound_key_uses_its_own_workspace_and_passes_the_header_on_for_verification()
    {
        var bound = Guid.NewGuid();

        var plan = WorkspaceResolutionRules.Decide(Key(scope: ApiKeyScope.WorkspaceBound, bound: bound), "user-1");

        Assert.Equal(WorkspaceResolutionKind.Bound, plan.Kind);
        Assert.Equal(bound, plan.WorkspaceId);
        Assert.Equal("user-1", plan.ExternalId);
    }

    [Fact]
    public void A_bound_key_without_a_header_is_still_fine()
    {
        var bound = Guid.NewGuid();

        var plan = WorkspaceResolutionRules.Decide(Key(scope: ApiKeyScope.WorkspaceBound, bound: bound), null);

        Assert.Equal(WorkspaceResolutionKind.Bound, plan.Kind);
        Assert.Null(plan.ExternalId);
    }

    [Fact]
    public void A_bound_key_that_lost_its_workspace_is_refused()
    {
        var plan = WorkspaceResolutionRules.Decide(Key(scope: ApiKeyScope.WorkspaceBound, bound: null), null);

        Assert.Equal(WorkspaceResolutionKind.Reject, plan.Kind);
        Assert.Equal(403, plan.ErrorStatus);
    }

    [Theory]
    [InlineData(WorkspaceStatus.Active, null)]
    [InlineData(WorkspaceStatus.Suspended, 403)]
    [InlineData(WorkspaceStatus.Deleting, 404)]
    [InlineData(WorkspaceStatus.Deleted, 404)]
    [InlineData("Whatever", 404)]
    public void Only_an_active_workspace_can_be_used(string status, int? expectedStatus)
        => Assert.Equal(expectedStatus, WorkspaceResolutionRules.CheckStatus(status)?.Status);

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
        var bound = Guid.NewGuid();

        var key = CallerKey.FromClaims(Principal(
            new Claim(PlatformClaims.KeyId, "12"),
            new Claim(PlatformClaims.KeyKind, "Management"),
            new Claim(PlatformClaims.KeyScope, "WorkspaceBound"),
            new Claim("CustomerId", "5"),
            new Claim(PlatformClaims.BoundWorkspaceId, bound.ToString()),
            new Claim(PlatformClaims.AutoCreateWorkspaces, "true"),
            new Claim(PlatformClaims.RateLimitPerMinute, "30")));

        Assert.NotNull(key);
        Assert.Equal(12, key!.KeyId);
        Assert.Equal(ApiKeyKind.Management, key.Kind);
        Assert.Equal(ApiKeyScope.WorkspaceBound, key.Scope);
        Assert.Equal(5, key.CustomerId);
        Assert.Equal(bound, key.BoundWorkspaceId);
        Assert.True(key.AutoCreateWorkspaces);
        Assert.Equal(30, key.RateLimitPerMinute);
    }

    [Fact]
    public void A_key_without_scope_or_rate_claims_is_a_plain_legacy_runtime_key()
    {
        var key = CallerKey.FromClaims(Principal(new Claim(PlatformClaims.KeyKind, "Runtime")));

        Assert.NotNull(key);
        Assert.Equal(ApiKeyScope.Legacy, key!.Scope);
        Assert.Null(key.RateLimitPerMinute);
        Assert.False(key.AutoCreateWorkspaces);
    }

    // ---------- who may call what ----------

    [Fact]
    public void A_management_key_can_only_call_endpoints_that_allow_it()
    {
        var management = Key(kind: ApiKeyKind.Management);

        Assert.False(PlatformAccessRules.MayCall(management, endpointAllowsManagementKey: false));
        Assert.True(PlatformAccessRules.MayCall(management, endpointAllowsManagementKey: true));
    }

    [Fact]
    public void Runtime_keys_and_admins_are_not_limited_by_the_management_rule()
    {
        Assert.True(PlatformAccessRules.MayCall(Key(kind: ApiKeyKind.Runtime), false));
        Assert.True(PlatformAccessRules.MayCall(null, false));
    }

    [Fact]
    public void Document_endpoints_accept_admins_and_scoped_runtime_keys_only()
    {
        Assert.True(PlatformAccessRules.MayUseWorkspaceData(null));
        Assert.True(PlatformAccessRules.MayUseWorkspaceData(Key(scope: ApiKeyScope.CustomerWide)));
        Assert.True(PlatformAccessRules.MayUseWorkspaceData(Key(scope: ApiKeyScope.WorkspaceBound)));

        Assert.False(PlatformAccessRules.MayUseWorkspaceData(Key(scope: ApiKeyScope.Legacy)));
        Assert.False(PlatformAccessRules.MayUseWorkspaceData(Key(kind: ApiKeyKind.Management)));
    }

    [Fact]
    public void Only_a_management_key_with_a_customer_counts_as_management()
    {
        Assert.True(PlatformAccessRules.IsManagementKey(Key(kind: ApiKeyKind.Management)));
        Assert.False(PlatformAccessRules.IsManagementKey(Key(kind: ApiKeyKind.Management, customerId: null)));
        Assert.False(PlatformAccessRules.IsManagementKey(Key(kind: ApiKeyKind.Runtime)));
        Assert.False(PlatformAccessRules.IsManagementKey(null));
    }

    // ---------- identity: workspace and conversation owner ----------

    [Fact]
    public void Without_a_resolved_workspace_the_caller_is_on_the_global_workspace_and_keeps_the_old_owner_key()
    {
        var caller = CallerIdentity.FromClaims(Principal(new Claim("CustomerId", "42"), new Claim(ClaimTypes.Name, "acme")));

        Assert.Equal(WorkspaceDefaults.GlobalId, caller.WorkspaceId);
        Assert.Equal("customer:42", caller.OwnerId);
    }

    [Fact]
    public void A_resolved_workspace_makes_the_conversation_owner_per_customer_and_workspace()
    {
        var workspace = Guid.NewGuid();

        var caller = CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "42"),
            new Claim(ClaimTypes.Name, "acme"),
            new Claim(PlatformClaims.ResolvedWorkspaceId, workspace.ToString())));

        Assert.Equal(workspace, caller.WorkspaceId);
        Assert.Equal($"customer:42:ws:{workspace:N}", caller.OwnerId);
    }

    [Fact]
    public void Two_workspaces_of_one_customer_never_share_a_conversation_owner()
    {
        string Owner(Guid ws) => CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "42"),
            new Claim(PlatformClaims.ResolvedWorkspaceId, ws.ToString()))).OwnerId;

        Assert.NotEqual(Owner(Guid.NewGuid()), Owner(Guid.NewGuid()));
    }

    [Fact]
    public void An_admin_in_a_workspace_keeps_the_admin_owner()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim(ClaimTypes.NameIdentifier, "7"),
            new Claim(ClaimTypes.Name, "admin"),
            new Claim(PlatformClaims.ResolvedWorkspaceId, Guid.NewGuid().ToString())));

        Assert.Equal("user:7", caller.OwnerId);
        Assert.NotEqual(WorkspaceDefaults.GlobalId, caller.WorkspaceId);
    }

    [Fact]
    public void An_empty_resolved_workspace_claim_is_treated_as_global()
    {
        var caller = CallerIdentity.FromClaims(Principal(
            new Claim("CustomerId", "1"),
            new Claim(PlatformClaims.ResolvedWorkspaceId, Guid.Empty.ToString())));

        Assert.Equal(WorkspaceDefaults.GlobalId, caller.WorkspaceId);
    }

    [Fact]
    public void The_customer_context_default_reports_the_global_workspace()
    {
        ICustomerContext context = new FakeContext();

        Assert.Equal(WorkspaceDefaults.GlobalId, context.WorkspaceId);
        Assert.False(context.IsTenantWorkspace);
    }

    private sealed class FakeContext : ICustomerContext
    {
        public int? CustomerId => null;
        public string OwnerId => string.Empty;
        public string Username => string.Empty;
    }

    // ---------- conversations ----------

    [Fact]
    public void Non_tenant_callers_keep_the_previous_conversation_behavior()
        => Assert.True(ChatSessionAccess.MayContinue(false, WorkspaceDefaults.GlobalId, Guid.NewGuid(), "a", "b"));

    [Fact]
    public void A_tenant_continues_only_its_own_conversation()
    {
        var ws = Guid.NewGuid();

        Assert.True(ChatSessionAccess.MayContinue(true, ws, ws, "customer:1:ws:x", "customer:1:ws:x"));
        Assert.False(ChatSessionAccess.MayContinue(true, ws, Guid.NewGuid(), "customer:1:ws:x", "customer:1:ws:x"));
        Assert.False(ChatSessionAccess.MayContinue(true, ws, ws, "customer:1:ws:x", "customer:1:ws:y"));
    }

    // ---------- limits ----------

    [Fact]
    public void The_workspace_limit_wins_over_the_customer_default_and_null_means_unlimited()
    {
        var limits = WorkspaceLimitRules.Effective(10, null, 5, 100, 200, null);

        Assert.Equal(10, limits.MaxDocuments);
        Assert.Equal(200, limits.MaxStorageMb);
        Assert.Equal(5, limits.MaxRequestsPerDay);

        var none = WorkspaceLimitRules.Effective(null, null, null, null, null, null);
        Assert.Null(none.MaxDocuments);
        Assert.Null(none.MaxStorageMb);
        Assert.Null(none.MaxRequestsPerDay);
    }

    [Fact]
    public void Unlimited_workspaces_can_always_upload()
        => Assert.Null(WorkspaceLimitRules.CheckUpload(new(null, null, null), 1_000_000, long.MaxValue / 4, 1_000_000));

    [Fact]
    public void The_document_limit_is_checked_before_a_new_document_is_added()
    {
        var limits = new EffectiveWorkspaceLimits(2, null, null);

        Assert.Null(WorkspaceLimitRules.CheckUpload(limits, 1, 0, 10));
        Assert.Equal(WorkspaceLimitRules.DocumentLimit, WorkspaceLimitRules.CheckUpload(limits, 2, 0, 10)?.Code);
    }

    [Fact]
    public void A_rebuild_of_an_existing_document_does_not_count_as_a_new_document()
    {
        var limits = new EffectiveWorkspaceLimits(2, null, null);

        Assert.Null(WorkspaceLimitRules.CheckUpload(limits, 2, 0, 10, countsAsNewDocument: false));
    }

    [Fact]
    public void The_storage_limit_counts_existing_bytes_plus_the_new_file()
    {
        var limits = new EffectiveWorkspaceLimits(null, 1, null);
        const long oneMb = 1024 * 1024;

        Assert.Null(WorkspaceLimitRules.CheckUpload(limits, 1, oneMb - 100, 100));
        Assert.Equal(WorkspaceLimitRules.StorageLimit, WorkspaceLimitRules.CheckUpload(limits, 1, oneMb - 100, 101)?.Code);
    }

    [Fact]
    public void The_daily_request_limit_blocks_once_it_is_used_up()
    {
        var limits = new EffectiveWorkspaceLimits(null, null, 3);

        Assert.Null(WorkspaceLimitRules.CheckRequest(limits, 2));
        Assert.Equal(WorkspaceLimitRules.DailyRequestLimit, WorkspaceLimitRules.CheckRequest(limits, 3)?.Code);
        Assert.Null(WorkspaceLimitRules.CheckRequest(new(null, null, null), 999));
    }

    // ---------- per-key rate limit ----------

    [Fact]
    public void A_key_without_a_rate_limit_is_never_limited()
    {
        var limiter = new KeyRateLimiter();
        var now = new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

        for (var i = 0; i < 1000; i++)
            Assert.True(limiter.TryAcquire(1, null, now));
    }

    [Fact]
    public void A_key_is_limited_per_minute_and_the_window_resets()
    {
        var limiter = new KeyRateLimiter();
        var now = new DateTime(2026, 11, 28, 10, 0, 5, DateTimeKind.Utc);

        Assert.True(limiter.TryAcquire(1, 2, now));
        Assert.True(limiter.TryAcquire(1, 2, now.AddSeconds(10)));
        Assert.False(limiter.TryAcquire(1, 2, now.AddSeconds(20)));

        // Next minute: a fresh window.
        Assert.True(limiter.TryAcquire(1, 2, now.AddSeconds(60)));
    }

    [Fact]
    public void Rate_limits_are_counted_per_key()
    {
        var limiter = new KeyRateLimiter();
        var now = new DateTime(2026, 11, 28, 10, 0, 5, DateTimeKind.Utc);

        Assert.True(limiter.TryAcquire(1, 1, now));
        Assert.False(limiter.TryAcquire(1, 1, now));
        Assert.True(limiter.TryAcquire(2, 1, now));
    }

    // ---------- instructions ----------

    private static CachedRagInstruction Instr(string text, bool systematic, int minute)
        => new(text, systematic, new DateTime(2026, 1, 1, 0, minute, 0));

    [Fact]
    public void A_workspace_without_overrides_sees_the_global_instructions()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("g-tone", false, 1), Instr("g-template", true, 2)], []);

        Assert.Equal(["g-tone", "g-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Workspace_instructions_replace_the_global_ones_of_the_same_kind()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("g-tone", false, 1), Instr("g-template", true, 2)],
            [Instr("w-tone", false, 3)]);

        // Own tone, global template (so the workspace still has a working message template).
        Assert.Equal(["w-tone", "g-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void A_workspace_can_override_both_kinds()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("g-tone", false, 1), Instr("g-template", true, 2)],
            [Instr("w-tone", false, 3), Instr("w-template", true, 4)]);

        Assert.Equal(["w-tone", "w-template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Merged_instructions_are_ordered_by_creation_time_within_each_kind()
    {
        var merged = RagInstructionSelection.Merge(
            [Instr("b", false, 5), Instr("a", false, 1), Instr("template", true, 3)], []);

        Assert.Equal(["a", "b", "template"], merged.Select(m => m.Content));
    }

    [Fact]
    public void Only_a_real_tenant_has_its_own_instruction_rows()
    {
        var tenant = Guid.NewGuid();

        Assert.Null(WorkspaceDefaults.InstructionScope(WorkspaceDefaults.GlobalId));
        Assert.Equal(tenant, WorkspaceDefaults.InstructionScope(tenant));
    }

    // ---------- model defaults (what existing data and keys get) ----------

    [Fact]
    public void Existing_keys_stay_runtime_and_legacy_by_default()
    {
        var key = new AiApiKey();

        Assert.Equal(ApiKeyKind.Runtime, key.Kind);
        Assert.Equal(ApiKeyScope.Legacy, key.Scope);
        Assert.Null(key.WorkspaceId);
        Assert.False(key.AutoCreateWorkspaces);
        Assert.Null(key.RateLimitPerMinute);
    }

    [Fact]
    public void New_data_defaults_to_the_global_workspace()
    {
        Assert.Equal(WorkspaceDefaults.GlobalId, new RagDocument().WorkspaceId);
        Assert.Equal(WorkspaceDefaults.GlobalId, new RagDocumentChunk().WorkspaceId);
        Assert.Equal(WorkspaceDefaults.GlobalId, new AiChatSession().WorkspaceId);
        Assert.Null(new RagInstruction().WorkspaceId);
        Assert.Null(new UsageRecord().WorkspaceId);
    }

    [Fact]
    public void A_new_workspace_is_active()
    {
        Assert.Equal(WorkspaceStatus.Active, new Workspace().Status);
        Assert.Equal(new Guid("00000000-0000-0000-0000-000000000001"), WorkspaceDefaults.GlobalId);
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
