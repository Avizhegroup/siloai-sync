using SiloAI.Application.Shared;
using SiloAI.Application.Shared.Features;
using SiloAI.Domains;
using Xunit;

namespace SiloAI.Tests;

/// <summary>
/// The /rag-instructions page and the instruction API. Updating an instruction used to answer
/// "404 Not Found" whenever the customer the panel had picked did not match the instruction's owner;
/// the rules that decide this are pure, so they are tested here without a database.
/// </summary>
public class RagInstructionTests
{
    private static readonly RagInstruction Legacy = new() { CustomerId = null };
    private static readonly RagInstruction One = new() { CustomerId = 1 };
    private static readonly RagInstruction Two = new() { CustomerId = 2 };
    private static readonly RagInstruction[] All = [Legacy, One, Two];

    private static void AssertSeq<T>(IEnumerable<T> expected, IEnumerable<T> actual)
        => Assert.True(
            expected.SequenceEqual(actual),
            $"Expected [{string.Join(", ", expected)}] but got [{string.Join(", ", actual)}]");

    private static List<RagInstruction> Addressable(DataScope scope)
        => All.AsQueryable().Where(scope.AddressableInstructions()).ToList();

    private static List<RagInstruction> Manageable(DataScope scope)
        => All.AsQueryable().Where(scope.ManageableInstructions()).ToList();

    // ---------- who may open / update / delete an instruction by id ----------

    [Fact]
    public void An_admin_who_picked_a_customer_can_still_update_any_listed_instruction()
    {
        // The regression: customer 1 picked, instruction of customer 2 (or a legacy one) addressed => 404.
        var scope = new DataScope(1, null, true);

        AssertSeq(All, Addressable(scope));
    }

    [Fact]
    public void An_admin_without_a_customer_addresses_every_instruction()
        => AssertSeq(All, Addressable(new DataScope(null, null, true)));

    [Fact]
    public void An_admin_working_on_a_related_account_still_addresses_every_instruction()
        => AssertSeq(All, Addressable(new DataScope(2, Guid.NewGuid(), true)));

    [Fact]
    public void A_customer_addresses_only_its_own_instructions_whatever_the_account()
    {
        AssertSeq([One], Addressable(new DataScope(1, null, false)));
        AssertSeq([One], Addressable(new DataScope(1, Guid.NewGuid(), false)));
        AssertSeq([Two], Addressable(new DataScope(2, null, false)));
    }

    [Fact]
    public void A_customer_never_addresses_another_customers_instruction()
    {
        Assert.DoesNotContain(Two, Addressable(new DataScope(1, null, false)));
        Assert.DoesNotContain(One, Addressable(new DataScope(2, null, false)));
        Assert.DoesNotContain(Legacy, Addressable(new DataScope(1, null, false)));
    }

    [Fact]
    public void Listing_stays_narrower_than_addressing_for_an_admin_with_a_customer()
    {
        var scope = new DataScope(1, null, true);

        AssertSeq([One], Manageable(scope));
        AssertSeq(All, Addressable(scope));
    }

    // ---------- documents: rebuild / delete by id ----------

    private static readonly Guid AccountA = Guid.NewGuid();
    private static readonly RagDocument DocLegacy = new() { CustomerId = null };
    private static readonly RagDocument DocShared1 = new() { CustomerId = 1, RelatedAccountId = null };
    private static readonly RagDocument DocAccount1 = new() { CustomerId = 1, RelatedAccountId = AccountA };
    private static readonly RagDocument DocShared2 = new() { CustomerId = 2, RelatedAccountId = null };
    private static readonly RagDocument[] AllDocs = [DocLegacy, DocShared1, DocAccount1, DocShared2];

    private static List<RagDocument> AddressableDocs(DataScope scope)
        => AllDocs.AsQueryable().Where(scope.AddressableDocuments()).ToList();

    [Fact]
    public void An_admin_who_picked_a_customer_or_account_can_still_rebuild_or_delete_any_document()
    {
        AssertSeq(AllDocs, AddressableDocs(new DataScope(2, null, true)));
        AssertSeq(AllDocs, AddressableDocs(new DataScope(1, AccountA, true)));
        AssertSeq(AllDocs, AddressableDocs(new DataScope(null, null, true)));
    }

    [Fact]
    public void A_customer_keeps_the_narrow_document_rule_by_id()
    {
        AssertSeq([DocShared1], AddressableDocs(new DataScope(1, null, false)));
        AssertSeq([DocAccount1], AddressableDocs(new DataScope(1, AccountA, false)));
        AssertSeq([DocShared2], AddressableDocs(new DataScope(2, null, false)));
    }

    [Fact]
    public void Document_and_instruction_dtos_carry_the_owner_customer_and_its_name()
    {
        var instruction = new RagInstructionDto { CustomerId = 5, CustomerName = "Acme" };
        var document = new RagDocumentDto { CustomerId = 5, CustomerName = "Acme" };

        Assert.Equal("Acme", instruction.CustomerName);
        Assert.Equal(5, document.CustomerId);
        Assert.Null(new RagDocumentDto().CustomerName);
    }

    // ---------- moving an instruction or a document to another customer ----------

    [Fact]
    public void Not_asking_for_a_customer_keeps_the_owner_for_everyone()
    {
        Assert.False(RagInstructionRules.OwnerChanged(1, null));
        Assert.False(RagInstructionRules.OwnerChanged(1, 1));
        Assert.Null(RagInstructionRules.OwnerChangeError(false, 1, null));
        Assert.Null(RagInstructionRules.OwnerChangeError(false, 1, 1));
    }

    [Fact]
    public void An_admin_may_move_a_record_to_another_customer_or_give_a_legacy_one_an_owner()
    {
        Assert.True(RagInstructionRules.OwnerChanged(1, 2));
        Assert.True(RagInstructionRules.OwnerChanged(null, 2));
        Assert.Null(RagInstructionRules.OwnerChangeError(true, 1, 2));
        Assert.Null(RagInstructionRules.OwnerChangeError(true, null, 2));
    }

    [Fact]
    public void A_customer_may_not_move_a_record_to_another_customer()
        => Assert.NotNull(RagInstructionRules.OwnerChangeError(false, 1, 2));

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void A_non_positive_customer_id_is_refused(int requested)
        => Assert.NotNull(RagInstructionRules.OwnerChangeError(true, 1, requested));

    [Theory]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, false, true, false)]
    public void Moving_a_systematic_instruction_checks_the_target_customers_systematic_one(bool was, bool now, bool moved, bool expected)
        => Assert.Equal(expected, RagInstructionRules.MustCheckSystematicUniqueness(was, now, moved));

    [Fact]
    public void Document_metadata_has_the_same_length_limits_and_content_is_not_needed()
    {
        Assert.Null(RagInstructionRules.ValidateMetadata(null, null, null));
        Assert.NotNull(RagInstructionRules.ValidateMetadata(new string('k', RagInstructionRules.KeyMaxLength + 1), null, null));
        Assert.NotNull(RagInstructionRules.ValidateMetadata(null, new string('c', RagInstructionRules.CategoryMaxLength + 1), null));
        Assert.NotNull(RagInstructionRules.ValidateMetadata(null, null, new string('t', RagInstructionRules.TagsMaxLength + 1)));
    }

    [Fact]
    public void The_update_commands_keep_the_owner_unless_a_customer_is_sent()
    {
        Assert.Null(new UpdateRagInstructionCommand().CustomerId);
        Assert.Null(new UpdateRagDocumentCommand().CustomerId);
        Assert.Null(new UpdateRagDocumentCommand().DocType);
    }

    [Fact]
    public void The_documents_api_has_an_update_endpoint()
    {
        var path = RepoFile("SiloAI.Api", "Controllers", "RagDocumentsController.cs");

        if (path is null) return;

        Assert.Contains("[HttpPut(\"{id:guid}\")]", File.ReadAllText(path));
    }

    [Fact]
    public void Both_pages_let_the_admin_change_the_customer_of_an_existing_record_inside_the_form()
    {
        var instructions = RepoFile("SiloAI.UI", "Pages", "RagInstructions.razor");
        var knowledge = RepoFile("SiloAI.UI", "Pages", "Knowledge.razor");

        if (instructions is null || knowledge is null) return;

        var instructionsPage = File.ReadAllText(instructions);
        var knowledgePage = File.ReadAllText(knowledge);

        var form = instructionsPage.IndexOf("id=\"instruction-form\"", StringComparison.Ordinal);
        var select = instructionsPage.IndexOf("<CustomerSelect", StringComparison.Ordinal);
        var modal = instructionsPage.IndexOf("<Modal ", StringComparison.Ordinal);

        Assert.True(form >= 0 && select > form && select < modal, "The instruction's customer field must be inside the form.");
        Assert.Contains("StartEditAsync", knowledgePage);
        Assert.Contains("<CustomerSelect", knowledgePage);
        Assert.Contains("UpdateAsync", knowledgePage);
    }

    // ---------- rules for the texts of an instruction ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_optional_text_means_not_set(string? value)
        => Assert.Null(RagInstructionRules.NormalizeOptional(value));

    [Fact]
    public void An_optional_text_is_trimmed()
        => Assert.Equal("hr-policy", RagInstructionRules.NormalizeOptional("  hr-policy \n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \r\n ")]
    public void The_content_is_required(string? content)
        => Assert.NotNull(RagInstructionRules.Validate(content, null, null, null));

    [Fact]
    public void A_valid_instruction_has_no_error()
        => Assert.Null(RagInstructionRules.Validate("answer politely", "key", "category", "a,b"));

    [Fact]
    public void Optional_fields_may_be_empty()
        => Assert.Null(RagInstructionRules.Validate("text", null, "", "   "));

    [Fact]
    public void The_key_has_a_length_limit()
    {
        Assert.Null(RagInstructionRules.Validate("x", new string('k', RagInstructionRules.KeyMaxLength), null, null));
        Assert.NotNull(RagInstructionRules.Validate("x", new string('k', RagInstructionRules.KeyMaxLength + 1), null, null));
    }

    [Fact]
    public void The_category_has_a_length_limit()
    {
        Assert.Null(RagInstructionRules.Validate("x", null, new string('c', RagInstructionRules.CategoryMaxLength), null));
        Assert.NotNull(RagInstructionRules.Validate("x", null, new string('c', RagInstructionRules.CategoryMaxLength + 1), null));
    }

    [Fact]
    public void The_tags_have_a_length_limit()
    {
        Assert.Null(RagInstructionRules.Validate("x", null, null, new string('t', RagInstructionRules.TagsMaxLength)));
        Assert.NotNull(RagInstructionRules.Validate("x", null, null, new string('t', RagInstructionRules.TagsMaxLength + 1)));
    }

    [Fact]
    public void Surrounding_spaces_do_not_count_toward_a_limit()
        => Assert.Null(RagInstructionRules.Validate("x", "  " + new string('k', RagInstructionRules.KeyMaxLength) + "  ", null, null));

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    public void The_systematic_uniqueness_is_checked_only_when_an_instruction_becomes_systematic(bool was, bool now, bool expected)
        => Assert.Equal(expected, RagInstructionRules.MustCheckSystematicUniqueness(was, now));

    // ---------- the API tells the admin what went wrong ----------

    [Fact]
    public void A_message_property_is_the_error_text()
        => Assert.Equal("نمی‌شود", ApiErrorMessage.Extract(400, "{\"message\":\"نمی‌شود\"}"));

    [Fact]
    public void The_api_response_envelope_messages_are_joined()
        => Assert.Equal("a b", ApiErrorMessage.Extract(400, "{\"Successful\":false,\"Value\":null,\"Messages\":[\"a\",\"b\"]}"));

    [Fact]
    public void A_problem_details_title_is_used_when_nothing_better_exists()
        => Assert.Equal("Bad", ApiErrorMessage.Extract(400, "{\"title\":\"Bad\",\"status\":400}"));

    [Fact]
    public void A_message_wins_over_a_title()
        => Assert.Equal("M", ApiErrorMessage.Extract(400, "{\"title\":\"T\",\"message\":\"M\"}"));

    [Fact]
    public void Plain_text_is_shown_as_it_is()
        => Assert.Equal("Customer not found.", ApiErrorMessage.Extract(404, "Customer not found."));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<html><body>Not Found</body></html>")]
    [InlineData("{not json")]
    [InlineData("{\"unrelated\":1}")]
    public void An_unreadable_body_falls_back_to_the_status_text(string? body)
    {
        var message = ApiErrorMessage.Extract(404, body);

        Assert.Contains("یافت نشد", message);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(500)]
    public void Every_status_has_a_readable_fallback(int status)
        => Assert.False(string.IsNullOrWhiteSpace(ApiErrorMessage.Extract(status, null)));

    // ---------- model ----------

    [Fact]
    public void An_instruction_dto_carries_its_customer_and_is_shared_by_default()
        => Assert.Null(new RagInstructionDto().CustomerId);

    // ---------- the page: authorization and layout (source contract) ----------

    private static string? RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SiloAI.slnx")))
            dir = dir.Parent;

        return dir is null ? null : Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
    }

    [Fact]
    public void The_instructions_page_requires_the_admin_role()
    {
        var path = RepoFile("SiloAI.UI", "Pages", "RagInstructions.razor");

        if (path is null) return; // test run away from the source tree

        Assert.Contains("@attribute [Authorize(Policy = UiPolicies.AdminOnly)]", File.ReadAllText(path));
    }

    [Fact]
    public void The_sidebar_link_to_the_instructions_page_is_shown_to_admins_only()
    {
        var path = RepoFile("SiloAI.UI", "Shared", "MainLayout.razor");

        if (path is null) return;

        var layout = File.ReadAllText(path);

        var link = layout.IndexOf("href=\"/rag-instructions\"", StringComparison.Ordinal);
        Assert.True(link > 0, "The sidebar must link to /rag-instructions.");

        var open = layout.LastIndexOf("<AuthorizeView", link, StringComparison.Ordinal);
        var close = layout.LastIndexOf("</AuthorizeView>", link, StringComparison.Ordinal);

        Assert.True(open > close, "The link must sit inside an AuthorizeView that is still open.");
        Assert.Contains("UiPolicies.AdminOnly", layout.Substring(open, link - open));
    }

    [Fact]
    public void The_customer_picker_is_part_of_the_instruction_form()
    {
        var path = RepoFile("SiloAI.UI", "Pages", "RagInstructions.razor");

        if (path is null) return;

        var page = File.ReadAllText(path);

        var form = page.IndexOf("id=\"instruction-form\"", StringComparison.Ordinal);
        var picker = page.IndexOf("<DataScopePicker", StringComparison.Ordinal);
        var firstGrid = page.IndexOf("<TelerikGrid", StringComparison.Ordinal);

        Assert.True(form >= 0 && picker > form, "The customer picker must be inside the form card, not above it.");
        Assert.True(picker < firstGrid, "The picker belongs to the form, which comes before the list.");
        Assert.Contains("Embedded=\"true\"", page);
    }

    [Fact]
    public void The_instruction_list_is_a_modal_opened_from_the_form_and_shows_the_customer_name()
    {
        var path = RepoFile("SiloAI.UI", "Pages", "RagInstructions.razor");

        if (path is null) return;

        var page = File.ReadAllText(path);

        var modal = page.IndexOf("<Modal ", StringComparison.Ordinal);
        var grid = page.IndexOf("<TelerikGrid", StringComparison.Ordinal);

        Assert.True(modal >= 0 && grid > modal, "The instruction grid must live inside the modal.");
        Assert.Contains("OpenInstructionsModal", page);
        Assert.Contains("nameof(RagInstructionDto.CustomerId)", page);
        Assert.Contains("Title=\"مشتری\"", page);
    }

    [Fact]
    public void The_knowledge_page_has_the_customer_picker_inside_its_form_and_a_customer_column()
    {
        var path = RepoFile("SiloAI.UI", "Pages", "Knowledge.razor");

        if (path is null) return;

        var page = File.ReadAllText(path);

        var form = page.IndexOf("card-ai", StringComparison.Ordinal);
        var picker = page.IndexOf("<DataScopePicker", StringComparison.Ordinal);
        var modal = page.IndexOf("<Modal ", StringComparison.Ordinal);

        Assert.True(form >= 0 && picker > form, "The customer picker must be inside the upload form card.");
        Assert.True(picker < modal, "The picker belongs to the form, which comes before the file list.");
        Assert.Contains("Embedded=\"true\"", page);
        Assert.Contains("nameof(RagDocumentDto.CustomerName)", page);
    }
}
