namespace SiloAI.Domains;

public class AiApiContext(DbContextOptions<AiApiContext> options) : DbContext(options)
{
    public DbSet<AiApiKey> AiApiKeys { get; set; }
    public DbSet<AiAdminUser> AiAdminUsers { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<Workspace> Workspaces { get; set; }
    public DbSet<VideoGenerationJob> VideoGenerationJobs { get; set; }
    public DbSet<AiConversation> AiConversations { get; set; }
    public DbSet<RagDocument> RagDocuments { get; set; }
    public DbSet<RagDocumentChunk> RagDocumentChunks { get; set; }
    public DbSet<RagInstruction> RagInstructions { get; set; }
    public DbSet<AiChatSession> AiChatSessions { get; set; }
    public DbSet<LedgerAccount> LedgerAccounts { get; set; }
    public DbSet<LedgerTransaction> LedgerTransactions { get; set; }
    public DbSet<UsageRecord> UsageRecords { get; set; }
    public DbSet<FxRateSetting> FxRateSettings { get; set; }
    public DbSet<AiModel> AiModels { get; set; }
    public DbSet<CustomerModelAssignment> CustomerModelAssignments { get; set; }
    public DbSet<CustomerRelatedAccount> CustomerRelatedAccounts { get; set; }

    public DbSet<RagRetrievalGateSetting> RagRetrievalGateSettings { get; set; }
    public DbSet<RagRetrievalGateLog> RagRetrievalGateLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<VideoGenerationJob>(b =>
        {
            b.HasIndex(x => x.Status).HasDatabaseName("IX_tbl_VideoGenerationJobs_fld_Status");
            b.HasIndex(x => new { x.CustomerId, x.CreatedAt }).HasDatabaseName("IX_tbl_VideoGenerationJobs_fld_CustomerId_fld_CreatedAt");
        });

        modelBuilder.Entity<Workspace>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_tbl_AiWorkspaces_fld_Name");
        });

        modelBuilder.Entity<Customer>(b =>
        {
            b.HasIndex(x => x.WorkspaceId).HasDatabaseName("IX_tbl_AiCustomers_fld_WorkspaceId");
            b.HasOne(x => x.Workspace)
                .WithMany(w => w.Customers)
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RagDocument>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.FileHash).HasDatabaseName("IX_tbl_RagDocuments_fld_FileHash");
            b.HasIndex(x => x.Category).HasDatabaseName("IX_tbl_RagDocuments_fld_Category");
            b.HasIndex(x => x.DocType).HasDatabaseName("IX_tbl_RagDocuments_fld_DocType");
            b.HasIndex(x => new { x.WorkspaceId, x.RelatedAccountId }).HasDatabaseName("IX_tbl_RagDocuments_fld_WorkspaceId_fld_RelatedAccountId");
            b.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.RelatedAccount)
                .WithMany()
                .HasForeignKey(x => x.RelatedAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RagDocumentChunk>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Document)
                .WithMany(d => d.Chunks)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.DocumentId).HasDatabaseName("IX_tbl_RagDocumentChunks_fld_DocumentId");
            b.HasIndex(x => x.ChunkIndex).HasDatabaseName("IX_tbl_RagDocumentChunks_fld_ChunkIndex");
            b.HasIndex(x => x.RelatedAccountId).HasDatabaseName("IX_tbl_RagDocumentChunks_fld_RelatedAccountId");
        });

        modelBuilder.Entity<RagInstruction>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.DocType).HasDatabaseName("IX_tbl_RagInstructions_fld_DocType");
            b.HasIndex(x => x.Category).HasDatabaseName("IX_tbl_RagInstructions_fld_Category");
            b.HasIndex(x => x.CustomerId).HasDatabaseName("IX_tbl_RagInstructions_fld_CustomerId");
            b.HasIndex(x => x.WorkspaceId).HasDatabaseName("IX_tbl_RagInstructions_fld_WorkspaceId");
            b.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RagRetrievalGateSetting>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
            // HasFilter(null): unlike EF's default, the single default row (NULL workspace) must be unique too.
            b.HasIndex(x => x.WorkspaceId)
                .IsUnique()
                .HasDatabaseName("UX_tbl_RagRetrievalGateSettings_fld_WorkspaceId")
                .HasFilter(null);
        });

        modelBuilder.Entity<RagRetrievalGateLog>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.ChargeToman).HasColumnType("decimal(18,2)");
            b.HasIndex(x => x.WorkspaceId).HasDatabaseName("IX_tbl_RagRetrievalGateLogs_fld_WorkspaceId");
            b.HasIndex(x => x.CustomerId).HasDatabaseName("IX_tbl_RagRetrievalGateLogs_fld_CustomerId");
            b.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_tbl_RagRetrievalGateLogs_fld_CreatedAt");
        });

        modelBuilder.Entity<AiChatSession>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.OwnerKey).HasDatabaseName("IX_tbl_AiChatSessions_fld_OwnerKey");
            b.HasIndex(x => x.RelatedAccountId).HasDatabaseName("IX_tbl_AiChatSessions_fld_RelatedAccountId");
        });

        modelBuilder.Entity<LedgerAccount>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Customer)
                .WithOne(c => c.LedgerAccount)
                .HasForeignKey<LedgerAccount>(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.CustomerId)
                .IsUnique()
                .HasDatabaseName("IX_tbl_LedgerAccounts_fld_CustomerId");
        });

        modelBuilder.Entity<LedgerTransaction>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Account)
                .WithMany(a => a.Transactions)
                .HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.UsageRecord)
                .WithMany()
                .HasForeignKey(x => x.UsageRecordId)
                // NO ACTION: SQL Server rejects SetNull here as a second cascade path
                // from tbl_AiCustomers (via tbl_UsageRecords). The ledger is append-only
                // anyway, so a transaction row must never be rewritten on usage deletes.
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.IdempotencyKey)
                .IsUnique()
                .HasDatabaseName("UX_tbl_LedgerTransactions_fld_IdempotencyKey");
            b.HasIndex(x => x.AccountId).HasDatabaseName("IX_tbl_LedgerTransactions_fld_AccountId");
            b.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_tbl_LedgerTransactions_fld_CreatedAt");
        });

        modelBuilder.Entity<UsageRecord>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Customer)
                .WithMany(c => c.UsageRecords)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.CustomerId).HasDatabaseName("IX_tbl_UsageRecords_fld_CustomerId");
            b.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_tbl_UsageRecords_fld_CreatedAt");
            b.HasIndex(x => new { x.RelatedAccountId, x.CreatedAt }).HasDatabaseName("IX_tbl_UsageRecords_fld_RelatedAccountId_fld_CreatedAt");
        });

        modelBuilder.Entity<CustomerRelatedAccount>(b =>
        {
            b.HasKey(x => x.Id);
            // A customer's data (accounts, documents, instructions) is removed before the customer itself.
            b.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => new { x.CustomerId, x.ExternalId })
                .IsUnique()
                .HasDatabaseName("UX_tbl_CustomerRelatedAccounts_fld_CustomerId_fld_ExternalId");
        });

        modelBuilder.Entity<FxRateSetting>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.EffectiveFrom)
                .HasDatabaseName("IX_tbl_FxRateSettings_fld_EffectiveFrom");
        });

        modelBuilder.Entity<AiModel>(b =>
        {
            b.HasKey(x => x.Id);

            b.Property(x => x.InputPricePerMillionTokens).HasColumnType("decimal(18,8)");
            b.Property(x => x.OutputPricePerMillionTokens).HasColumnType("decimal(18,8)");
            b.Property(x => x.CachedInputPricePerMillionTokens).HasColumnType("decimal(18,8)");

            b.HasIndex(x => x.Identifier)
                .IsUnique()
                .HasDatabaseName("UX_tbl_AiModels_fld_Identifier");

            // Only one Rag-kind model may be the active embedding model at a time — it is
            // shared infrastructure (every chunk in the knowledge base is embedded with it),
            // not a per-customer or per-call choice.
            b.HasIndex(x => x.IsDefaultRagModel)
                .IsUnique()
                .HasDatabaseName("UX_tbl_AiModels_fld_IsDefaultRagModel")
                .HasFilter("[fld_IsDefaultRagModel] = 1");
        });

        modelBuilder.Entity<CustomerModelAssignment>(b =>
        {
            b.HasKey(x => x.Id);

            b.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.AiModel)
                .WithMany(m => m.Assignments)
                .HasForeignKey(x => x.AiModelId)
                .OnDelete(DeleteBehavior.Restrict);

            // One override per (customer, feature)...
            b.HasIndex(x => new { x.CustomerId, x.Feature })
                .IsUnique()
                .HasDatabaseName("UX_tbl_CustomerModelAssignments_fld_CustomerId_fld_Feature")
                .HasFilter("[fld_CustomerId] IS NOT NULL");

            // ...and at most one global default (CustomerId IS NULL) per feature. SQL Server
            // treats every NULL as distinct in a normal unique index, so this needs its own
            // filtered index rather than being covered by the one above.
            b.HasIndex(x => x.Feature)
                .IsUnique()
                .HasDatabaseName("UX_tbl_CustomerModelAssignments_fld_Feature_Default")
                .HasFilter("[fld_CustomerId] IS NULL");
        });
    }
}
