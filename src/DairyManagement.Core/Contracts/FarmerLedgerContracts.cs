using System.ComponentModel.DataAnnotations;
using DairyManagement.Core.Entities;

namespace DairyManagement.Core.Contracts;

public sealed record FarmerLedgerEntryDetails(
    Guid Id,
    DateOnly EntryDate,
    FarmerLedgerEntryType EntryType,
    FarmerLedgerSourceType SourceType,
    Guid? SourceId,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal BalanceAfter,
    string Description,
    string? Reason,
    DateTimeOffset PostedAtUtc,
    string PostedBy);

public sealed record FarmerLedgerPage(
    Guid FarmerId,
    string FarmerCode,
    string FarmerName,
    decimal CurrentBalance,
    decimal BalanceBeforePage,
    bool HasOpeningBalance,
    IReadOnlyList<FarmerLedgerEntryDetails> Entries,
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<FarmerAdvanceRecoveryDetails>? AdvanceRecoveryMemos = null);

public sealed record FarmerLedgerBalance(Guid FarmerId, decimal Balance, bool HasOpeningBalance, DateTimeOffset AsOfUtc);

public sealed record SetFarmerOpeningBalanceRequest(
    [Range(typeof(decimal), "-9999999999999999.99", "9999999999999999.99")] decimal SignedAmount,
    DateOnly EffectiveDate,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);
