namespace DairyManagement.Core.Entities;

public enum FarmerLedgerEntryType
{
    OpeningBalance = 1,
    MilkEarning = 2,
    Payment = 3,
    Deduction = 4,
    CreditAdjustment = 5,
    DebitAdjustment = 6,
    Reversal = 7,
    AdvanceDisbursement = 8,
    AdvanceRepayment = 9,
    AdvanceRepaymentReversal = 10
}

public enum FarmerLedgerSourceType
{
    OpeningBalance = 1,
    MilkCollection = 2,
    Payment = 3,
    Deduction = 4,
    Adjustment = 5,
    Reversal = 6,
    AdvanceDisbursement = 7,
    AdvanceRepayment = 8,
    AdvanceRepaymentReversal = 9,
    MilkQualityDecision = 10,
    MilkQualityPricing = 11
}

/// <summary>
/// Append-only financial history. Credit increases the dairy's liability to the farmer;
/// debit reduces it. A positive balance means the dairy owes the farmer.
/// </summary>
public sealed class FarmerLedgerEntry : ITenantOwnedEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Guid FarmerId { get; set; }
    public DateOnly EntryDate { get; set; }
    public FarmerLedgerEntryType EntryType { get; set; }
    public FarmerLedgerSourceType SourceType { get; set; }
    public Guid? SourceId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public required string Description { get; set; }
    public string? Reason { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public DateTimeOffset PostedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public required string PostedBy { get; set; }
}
