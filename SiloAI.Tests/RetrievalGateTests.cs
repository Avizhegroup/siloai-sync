using SiloAI.Application.Shared.Features;
using Xunit;

namespace SiloAI.Tests;

public class RetrievalGateTests
{
    [Theory]
    [InlineData(0.05, 0.2, true)]
    [InlineData(0.2, 0.2, false)]
    [InlineData(0.9, 0.2, false)]
    [InlineData(0.0, 0.0, false)]
    public void Only_a_score_below_the_threshold_skips_retrieval(double score, double threshold, bool skip)
        => Assert.Equal(skip, RetrievalGateRules.ShouldSkip(score, threshold));

    [Fact]
    public void A_missing_score_always_searches()
        => Assert.False(RetrievalGateRules.ShouldSkip(null, 0.5));

    [Theory]
    [InlineData(-0.1, false)]
    [InlineData(0.0, true)]
    [InlineData(0.5, true)]
    [InlineData(0.51, false)]
    [InlineData(double.NaN, false)]
    public void The_threshold_is_limited(double threshold, bool valid)
        => Assert.Equal(valid, RetrievalGateRules.Validate(threshold, null) is null);

    [Fact]
    public void A_too_long_scope_is_refused()
        => Assert.NotNull(RetrievalGateRules.Validate(0.2, new string('x', RetrievalGateRules.MaxScopeLength + 1)));

    [Fact]
    public void Attachments_blank_and_long_messages_are_not_gated()
    {
        Assert.True(RetrievalGateRules.CanGate("سلام", 0));
        Assert.False(RetrievalGateRules.CanGate("سلام", 1));
        Assert.False(RetrievalGateRules.CanGate("  ", 0));
        Assert.False(RetrievalGateRules.CanGate(new string('x', RetrievalGateRules.MaxGatedMessageLength + 1), 0));
    }

    [Fact]
    public void The_command_is_a_valid_noul_decision_with_the_context()
    {
        var command = RetrievalGateRules.BuildCommand(7, "and the second one?", "user: tags\nassistant: ...", " warehouse ");

        Assert.Equal(7, command.CustomerId);
        Assert.Null(DecisionRules.Validate(command));
        Assert.Equal(DecisionRules.Noul, command.Questions[RetrievalGateRules.QuestionId].Type);
        Assert.Equal("warehouse", command.State.GetProperty("knowledge_scope").GetString());
        Assert.Equal("and the second one?", command.State.GetProperty("message").GetString());
        Assert.True(command.State.TryGetProperty("previous", out _));
    }

    [Fact]
    public void Empty_context_is_left_out_of_the_state()
    {
        var command = RetrievalGateRules.BuildCommand(null, "hi", null, "");

        Assert.False(command.State.TryGetProperty("previous", out _));
        Assert.False(command.State.TryGetProperty("knowledge_scope", out _));
    }

    [Fact]
    public void The_stored_exchange_fits_its_column()
        => Assert.True(RetrievalGateRules.BuildExchange(new string('a', 9000), new string('b', 9000)).Length
                       <= RetrievalGateRules.MaxExchangeLength);

    // ---------- source contracts ----------

    private static string? Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : File.ReadAllText(Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray()));
    }

    [Fact]
    public void The_page_and_api_are_admin_only_and_the_link_is_for_admins()
    {
        var page = Read("SiloAI.UI", "Pages", "RetrievalGate.razor");
        var layout = Read("SiloAI.UI", "Shared", "MainLayout.razor");
        var controller = Read("SiloAI.Api", "Controllers", "RetrievalGateController.cs");

        if (page is null || layout is null || controller is null) return;

        Assert.Contains("@attribute [Authorize(Policy = UiPolicies.AdminOnly)]", page);
        Assert.Contains("<TelerikGrid", page);
        Assert.Contains("JwtBearerDefaults.AuthenticationScheme, Policy = AdminRolePolicy", controller);
        Assert.Contains("RetrievalGateController.AdminRolePolicy", Read("SiloAI.Api", "Program.Services.cs"));

        var link = layout.IndexOf("href=\"/retrieval-gate\"", StringComparison.Ordinal);
        Assert.True(link > 0);
        var open = layout.LastIndexOf("<AuthorizeView", link, StringComparison.Ordinal);
        Assert.True(open > layout.LastIndexOf("</AuthorizeView>", link, StringComparison.Ordinal));
        Assert.Contains("UiPolicies.AdminOnly", layout.Substring(open, link - open));
    }

    [Fact]
    public void The_gate_is_registered_fails_open_and_keeps_the_search_tool()
    {
        var di = Read("SiloAI.Application.Api", "ApplicationAiApiServices.cs");
        var gate = Read("SiloAI.Application.Api", "Services", "RagRetrievalGate.cs");
        var send = Read("SiloAI.Application.Api", "Features", "RagChat", "Commands", "Send", "RagChatSendHandler.cs");

        if (di is null || gate is null || send is null) return;

        Assert.Contains("AddScoped<IRagRetrievalGate, RagRetrievalGate>", di);
        Assert.Contains("ex is not InsufficientCreditException", gate);
        Assert.Contains("includeSearchTool: useRag", send);
        Assert.Contains("RequestPriceDto.Sum([gate.Price, price])", send);
    }

    [Fact]
    public void Gate_settings_belong_to_the_workspace()
    {
        var gate = Read("SiloAI.Application.Api", "Services", "RagRetrievalGate.cs");
        var send = Read("SiloAI.Application.Api", "Features", "RagChat", "Commands", "Send", "RagChatSendHandler.cs");

        if (gate is null || send is null) return;

        Assert.Contains("s.WorkspaceId == null || s.WorkspaceId == input.WorkspaceId", gate);
        Assert.Contains("new RetrievalGateInput(caller.WorkspaceId, request.CustomerId", send);
        Assert.Null(typeof(SaveRetrievalGateSettingCommand).GetProperty("CustomerId"));
        Assert.NotNull(typeof(SaveRetrievalGateSettingCommand).GetProperty("WorkspaceId"));
    }

    [Fact]
    public void The_migration_creates_both_tables_and_seeds_nothing()
    {
        var migration = Read("SiloAI.Domains", "Migrations", "20261230090000_AddRagRetrievalGate.cs");

        if (migration is null) return;

        Assert.Contains("tbl_RagRetrievalGateSettings", migration);
        Assert.Contains("tbl_RagRetrievalGateLogs", migration);
        Assert.Contains("fld_LastExchange", migration);
        Assert.DoesNotContain("InsertData", migration);
    }

    [Fact]
    public void The_move_to_workspaces_is_its_own_migration_and_is_safe_to_apply_on_either_schema()
    {
        var first = Read("SiloAI.Domains", "Migrations", "20261230090000_AddRagRetrievalGate.cs");
        var move = Read("SiloAI.Domains", "Migrations", "20261231090000_MoveRetrievalGateToWorkspace.cs");

        if (first is null || move is null) return;

        // Databases have already applied the first migration, so it must stay as released.
        Assert.Contains("fld_CustomerId", first);
        Assert.DoesNotContain("fld_WorkspaceId", first);
        Assert.Contains("COL_LENGTH(N'tbl_RagRetrievalGateSettings', N'fld_WorkspaceId') IS NULL", move);
        Assert.Contains("COL_LENGTH(N'tbl_RagRetrievalGateLogs', N'fld_WorkspaceId') IS NULL", move);
    }
}
