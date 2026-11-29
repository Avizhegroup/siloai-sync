namespace SiloAI.Application.Shared.Features;

public class CustomerDto
{
    public int Id { get; set; }
    public string Name { get; set; }

    /// <summary>
    /// The customer's remaining credit in Toman — read straight from the ledger account, the one and
    /// only place a balance is kept. Read-only: it changes through top-ups, adjustments and usage on
    /// the Financial page, never by editing the customer.
    /// </summary>
    public decimal BalanceToman { get; set; }

    /// <summary>true: usage stops when credit runs out. false: the balance may go negative.</summary>
    public bool StopOnInsufficientCredit { get; set; } = true;

    /// <summary>Customer-specific multiplier (ضریب). The dollar rate is global.</summary>
    public decimal Multiplier { get; set; } = CustomerPricingDefaults.Multiplier;

    public DateTime CreatedAt { get; set; }

    /// <summary>Limits for workspaces that do not set their own (null = unlimited). Used by platform customers.</summary>
    public int? DefaultMaxDocumentsPerWorkspace { get; set; }
    public int? DefaultMaxStorageMbPerWorkspace { get; set; }
    public int? DefaultMaxRequestsPerWorkspacePerDay { get; set; }
}
