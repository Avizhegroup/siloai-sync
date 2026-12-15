namespace SiloAI.Application.Shared.Features;

public class CreateCustomerRequest
{
    public string Name { get; set; }

    /// <summary>The workspace of the new customer. Null = the oldest workspace (the Default one).</summary>
    public int? WorkspaceId { get; set; }

    /// <summary>Starting credit in Toman. It is recorded as a ledger top-up, not stored on the customer.</summary>
    public decimal InitialCreditToman { get; set; }

    public bool StopOnInsufficientCredit { get; set; } = true;

    public decimal Multiplier { get; set; } = CustomerPricingDefaults.Multiplier;
}
