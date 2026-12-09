using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Contracts.Customers;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// The Workspace concept: a workspace groups customers; documents belong to a workspace; an
/// instruction belongs to a workspace and optionally to one customer of it. API keys, usage and the
/// ledger stay with the customer. The rules are pure and tested without a database; the migration and
/// the pages are guarded by source-contract tests.
/// </summary>
public class WorkspaceTests
{
    // ---------- workspace name / description ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_workspace_needs_a_name(string? name)
        => Assert.NotNull(WorkspaceRules.Validate(name, null));

    [Fact]
    public void A_workspace_name_and_description_have_length_limits()
    {
        Assert.Null(WorkspaceRules.Validate(new string('n', WorkspaceRules.NameMaxLength), new string('d', WorkspaceRules.DescriptionMaxLength)));
        Assert.NotNull(WorkspaceRules.Validate(new string('n', WorkspaceRules.NameMaxLength + 1), null));
        Assert.NotNull(WorkspaceRules.Validate("ok", new string('d', WorkspaceRules.DescriptionMaxLength + 1)));
    }

    [Fact]
    public void Surrounding_spaces_do_not_count_toward_the_workspace_limits()
        => Assert.Null(WorkspaceRules.Validate("  " + new string('n', WorkspaceRules.NameMaxLength) + "  ", null));

    // ---------- deleting a workspace ----------

    [Fact]
    public void An_empty_workspace_can_be_deleted()
        => Assert.Null(WorkspaceRules.DeleteBlockedReason(0, 0, 0));

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 2, 0)]
    [InlineData(0, 0, 3)]
    [InlineData(4, 5, 6)]
    public void A_workspace_that_still_holds_something_cannot_be_deleted(int customers, int documents, int instructions)
        => Assert.NotNull(WorkspaceRules.DeleteBlockedReason(customers, documents, instructions));

    [Fact]
    public void The_delete_message_names_what_is_left()
    {
        var message = WorkspaceRules.DeleteBlockedReason(2, 0, 7)!;

        Assert.Contains("2", message);
        Assert.Contains("7", message);
    }

    // ---------- where a new document / instruction is written ----------

    [Fact]
    public void A_customers_key_writes_only_to_its_own_workspace()
    {
        Assert.Equal(4, WorkspaceRules.ResolveWriteWorkspace(false, 4, null, false).WorkspaceId);
        Assert.Equal(4, WorkspaceRules.ResolveWriteWorkspace(false, 4, 4, true).WorkspaceId);
        Assert.NotNull(WorkspaceRules.ResolveWriteWorkspace(false, 4, 5, false).Error);
        Assert.NotNull(WorkspaceRules.ResolveWriteWorkspace(false, null, null, false).Error);
    }

    [Fact]
    public void An_admin_chooses_the_workspace_or_works_through_a_customers()
    {
        Assert.Equal(9, WorkspaceRules.ResolveWriteWorkspace(true, null, 9, false).WorkspaceId);
        Assert.Equal(4, WorkspaceRules.ResolveWriteWorkspace(true, 4, null, false).WorkspaceId);
        Assert.Equal(9, WorkspaceRules.ResolveWriteWorkspace(true, 4, 9, false).WorkspaceId);
        Assert.NotNull(WorkspaceRules.ResolveWriteWorkspace(true, null, null, false).Error);
        Assert.NotNull(WorkspaceRules.ResolveWriteWorkspace(true, null, 0, false).Error);
    }

    [Fact]
    public void A_document_private_to_an_account_must_live_in_that_accounts_workspace()
    {
        Assert.Equal(4, WorkspaceRules.ResolveWriteWorkspace(true, 4, 4, true).WorkspaceId);
        Assert.NotNull(WorkspaceRules.ResolveWriteWorkspace(true, 4, 9, true).Error);
    }

    // ---------- the owner of a new instruction ----------

    [Fact]
    public void A_new_instruction_without_a_customer_applies_to_the_whole_workspace()
    {
        var plan = WorkspaceRules.PlanNewInstructionOwner(3, null, null);

        Assert.Null(plan.Error);
        Assert.Equal(3, plan.WorkspaceId);
        Assert.Null(plan.CustomerId);
    }

    [Fact]
    public void A_new_instruction_for_a_customer_needs_that_customer_to_belong_to_the_workspace()
    {
        var ok = WorkspaceRules.PlanNewInstructionOwner(3, 10, 3);

        Assert.Null(ok.Error);
        Assert.Equal(10, ok.CustomerId);

        Assert.NotNull(WorkspaceRules.PlanNewInstructionOwner(3, 10, 4).Error);
        Assert.NotNull(WorkspaceRules.PlanNewInstructionOwner(3, 10, null).Error);
    }

    // ---------- the owner of an edited instruction ----------

    [Fact]
    public void Editing_without_owner_changes_keeps_the_workspace_and_the_customer()
    {
        var plan = WorkspaceRules.PlanInstructionOwner(3, 10, null, null, false, null);

        Assert.Null(plan.Error);
        Assert.Equal(3, plan.WorkspaceId);
        Assert.Equal(10, plan.CustomerId);

        var wide = WorkspaceRules.PlanInstructionOwner(3, null, null, null, false, null);

        Assert.Equal(3, wide.WorkspaceId);
        Assert.Null(wide.CustomerId);
    }

    [Fact]
    public void An_instruction_can_become_workspace_wide_or_move_to_another_customer_of_its_workspace()
    {
        var wide = WorkspaceRules.PlanInstructionOwner(3, 10, null, null, true, null);

        Assert.Null(wide.Error);
        Assert.Null(wide.CustomerId);

        var other = WorkspaceRules.PlanInstructionOwner(3, 10, null, 11, false, 3);

        Assert.Null(other.Error);
        Assert.Equal(11, other.CustomerId);
    }

    [Fact]
    public void An_instruction_cannot_be_limited_to_a_customer_of_another_workspace()
        => Assert.NotNull(WorkspaceRules.PlanInstructionOwner(3, null, null, 11, false, 4).Error);

    [Fact]
    public void Wide_and_customer_specific_cannot_be_asked_together()
        => Assert.NotNull(WorkspaceRules.PlanInstructionOwner(3, null, null, 11, true, 3).Error);

    [Fact]
    public void Moving_to_another_workspace_needs_a_customer_of_it_or_workspace_wide()
    {
        // The kept customer belongs to the old workspace: it cannot follow the instruction.
        Assert.NotNull(WorkspaceRules.PlanInstructionOwner(3, 10, 4, null, false, null).Error);

        var wide = WorkspaceRules.PlanInstructionOwner(3, 10, 4, null, true, null);

        Assert.Null(wide.Error);
        Assert.Equal(4, wide.WorkspaceId);
        Assert.Null(wide.CustomerId);

        var toCustomer = WorkspaceRules.PlanInstructionOwner(3, 10, 4, 12, false, 4);

        Assert.Null(toCustomer.Error);
        Assert.Equal(4, toCustomer.WorkspaceId);
        Assert.Equal(12, toCustomer.CustomerId);
    }

    [Fact]
    public void A_workspace_wide_instruction_can_move_workspace_without_a_customer()
    {
        var plan = WorkspaceRules.PlanInstructionOwner(3, null, 4, null, false, null);

        Assert.Null(plan.Error);
        Assert.Equal(4, plan.WorkspaceId);
        Assert.Null(plan.CustomerId);
    }

    // ---------- model ----------

    [Fact]
    public void A_new_workspace_is_empty_and_a_new_customer_has_no_workspace_until_one_is_set()
    {
        Assert.Empty(new Workspace().Customers);
        Assert.Equal(string.Empty, new Workspace().Name);
        Assert.Equal(0, new Customer().WorkspaceId);
        Assert.Null(new Customer().Workspace);
    }

    [Fact]
    public void Workspace_dtos_and_commands_have_the_expected_shape()
    {
        var dto = new WorkspaceDto { Id = 1, Name = "Banks", CustomerCount = 2, DocumentCount = 3, InstructionCount = 4 };

        Assert.Equal(2, dto.CustomerCount);
        Assert.Equal(3, dto.DocumentCount);
        Assert.Equal(4, dto.InstructionCount);
        Assert.Equal(string.Empty, new CreateWorkspaceCommand().Name);
        Assert.Equal(0, new UpdateWorkspaceCommand().Id);
        Assert.Equal(0, new DeleteWorkspaceCommand().Id);
    }

    [Fact]
    public void The_caller_identity_carries_the_resolved_workspace()
    {
        var identity = CallerIdentity.FromClaims(Principal(
            new System.Security.Claims.Claim("CustomerId", "5"),
            new System.Security.Claims.Claim(RelatedAccountClaims.ResolvedWorkspaceId, "7")));

        ICustomerContext context = new TestContext(identity);

        Assert.Equal(7, identity.WorkspaceId);
        Assert.Equal(new DataScope(5, null, false, 7), context.DataScope);
    }

    [Fact]
    public void Without_a_resolved_workspace_the_scope_has_none()
    {
        var identity = CallerIdentity.FromClaims(Principal(new System.Security.Claims.Claim("CustomerId", "5")));

        Assert.Null(identity.WorkspaceId);
    }

    private static System.Security.Claims.ClaimsPrincipal Principal(params System.Security.Claims.Claim[] claims)
        => new(new System.Security.Claims.ClaimsIdentity(claims, "test"));

    private sealed class TestContext(CallerIdentity identity) : ICustomerContext
    {
        public int? CustomerId => identity.CustomerId;
        public string OwnerId => identity.OwnerId;
        public string Username => identity.Username;
        public int? DataCustomerId => identity.DataCustomerId;
        public Guid? RelatedAccountId => identity.RelatedAccountId;
        public bool IsAdmin => identity.IsAdmin;
        public int? WorkspaceId => identity.WorkspaceId;
    }

    // ---------- source contracts: migration, snapshot, API and pages ----------

    private static string? RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
    }

    private static string? Read(params string[] parts)
    {
        var path = RepoFile(parts);

        return path is null ? null : File.ReadAllText(path);
    }

    [Fact]
    public void The_workspace_migration_exists_with_its_designer_and_is_in_the_snapshot()
    {
        var migrations = RepoFile("SiloAI.Domains", "Migrations");

        if (migrations is null) return;

        Assert.True(File.Exists(Path.Combine(migrations, "20261201090000_AddWorkspaces.cs")));
        Assert.True(File.Exists(Path.Combine(migrations, "20261201090000_AddWorkspaces.Designer.cs")));

        var designer = File.ReadAllText(Path.Combine(migrations, "20261201090000_AddWorkspaces.Designer.cs"));
        var snapshot = File.ReadAllText(Path.Combine(migrations, "AiApiContextModelSnapshot.cs"));

        Assert.Contains("[Migration(\"20261201090000_AddWorkspaces\")]", designer);

        // The Designer and the snapshot describe the same model.
        var marker = "#pragma warning disable 612, 618";

        Assert.Equal(
            snapshot[snapshot.IndexOf(marker, StringComparison.Ordinal)..],
            designer[designer.IndexOf(marker, StringComparison.Ordinal)..]);

        Assert.Contains("tbl_AiWorkspaces", snapshot);
        Assert.Contains("UX_tbl_AiWorkspaces_fld_Name", snapshot);
        Assert.Contains("IX_tbl_AiCustomers_fld_WorkspaceId", snapshot);
        Assert.Contains("IX_tbl_RagDocuments_fld_WorkspaceId_fld_RelatedAccountId", snapshot);
        Assert.Contains("IX_tbl_RagInstructions_fld_WorkspaceId", snapshot);
        Assert.DoesNotContain("IX_tbl_RagDocuments_fld_CustomerId_fld_RelatedAccountId", snapshot);
    }

    [Fact]
    public void The_workspace_migration_moves_existing_data_and_can_be_reverted()
    {
        var migration = Read("SiloAI.Domains", "Migrations", "20261201090000_AddWorkspaces.cs");

        if (migration is null) return;

        Assert.Contains("protected override void Up", migration);
        Assert.Contains("protected override void Down", migration);
        Assert.Contains("N'Default'", migration);
        Assert.Contains("tbl_AiCustomers", migration);
        Assert.Contains("tbl_RagDocuments", migration);
        Assert.Contains("tbl_RagDocumentChunks", migration);
        Assert.Contains("tbl_RagInstructions", migration);

        // The old owner column of documents and chunks goes; instructions keep their optional customer.
        Assert.Contains("DropColumn(\n                name: \"fld_CustomerId\",\n                table: \"tbl_RagDocuments\")", migration.Replace("\r\n", "\n"));
        Assert.Contains("DropColumn(\n                name: \"fld_CustomerId\",\n                table: \"tbl_RagDocumentChunks\")", migration.Replace("\r\n", "\n"));
        Assert.DoesNotContain("DropColumn(\n                name: \"fld_CustomerId\",\n                table: \"tbl_RagInstructions\")", migration.Replace("\r\n", "\n"));
    }

    [Fact]
    public void Entities_put_documents_under_a_workspace_and_keep_money_with_the_customer()
    {
        var document = Read("SiloAI.Domains", "Entities", "RagDocument.cs");
        var customer = Read("SiloAI.Domains", "Entities", "Customer.cs");
        var ledger = Read("SiloAI.Domains", "Entities", "LedgerAccount.cs");
        var usage = Read("SiloAI.Domains", "Entities", "UsageRecord.cs");
        var key = Read("SiloAI.Domains", "Entities", "AiApiKey.cs");

        if (document is null || customer is null || ledger is null || usage is null || key is null) return;

        Assert.Contains("fld_WorkspaceId", document);
        Assert.DoesNotContain("fld_CustomerId", document);
        Assert.Contains("fld_WorkspaceId", customer);

        // API keys, usage and the ledger stay with the customer, untouched by workspaces.
        Assert.Contains("fld_CustomerId", ledger);
        Assert.Contains("fld_CustomerId", usage);
        Assert.Contains("fld_CustomerId", key);
        Assert.DoesNotContain("Workspace", ledger);
        Assert.DoesNotContain("Workspace", usage);
        Assert.DoesNotContain("Workspace", key);
    }

    [Fact]
    public void The_workspaces_api_is_admin_only_and_the_upload_takes_a_workspace()
    {
        var workspaces = Read("SiloAI.Api", "Controllers", "WorkspacesController.cs");
        var documents = Read("SiloAI.Api", "Controllers", "RagDocumentsController.cs");

        if (workspaces is null || documents is null) return;

        Assert.Contains("[Route(\"admin/workspaces\")]", workspaces);
        Assert.Contains("JwtBearerDefaults.AuthenticationScheme", workspaces);
        Assert.DoesNotContain("ApiKey", workspaces);
        Assert.Contains("[FromForm] int? workspaceId", documents);
    }

    [Fact]
    public void The_workspaces_page_is_admin_only_and_linked_from_the_sidebar_for_admins()
    {
        var page = Read("SiloAI.UI", "Pages", "Workspaces.razor");
        var layout = Read("SiloAI.UI", "Shared", "MainLayout.razor");

        if (page is null || layout is null) return;

        Assert.Contains("@page \"/workspaces\"", page);
        Assert.Contains("@attribute [Authorize(Policy = UiPolicies.AdminOnly)]", page);
        Assert.Contains("<TelerikGrid", page);

        var link = layout.IndexOf("href=\"/workspaces\"", StringComparison.Ordinal);
        Assert.True(link > 0, "The sidebar must link to /workspaces.");

        var open = layout.LastIndexOf("<AuthorizeView", link, StringComparison.Ordinal);
        var close = layout.LastIndexOf("</AuthorizeView>", link, StringComparison.Ordinal);

        Assert.True(open > close, "The link must sit inside an AuthorizeView that is still open.");
        Assert.Contains("UiPolicies.AdminOnly", layout.Substring(open, link - open));
    }

    [Fact]
    public void The_customers_page_chooses_and_shows_the_workspace()
    {
        var page = Read("SiloAI.UI", "Pages", "Customers.razor");
        var code = Read("SiloAI.UI", "Pages", "Customers.razor.cs");

        if (page is null || code is null) return;

        Assert.Contains("<WorkspaceSelect", page);
        Assert.Contains("nameof(CustomerDto.WorkspaceName)", page);
        Assert.Contains("WorkspaceId = _newWorkspaceId", code);
        Assert.Contains("WorkspaceId = _editWorkspaceId", code);
    }
}
