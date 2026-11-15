using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using DairyManagement.Core.Contracts;
using DairyManagement.Core.Entities;

namespace DairyManagement.Web.ViewModels;

public sealed class BankAccountForm
{
    public BankBeneficiaryType BeneficiaryType { get; set; }
    [Required] public Guid BeneficiaryId { get; set; }
    [Required, StringLength(160, MinimumLength = 2)] public string AccountHolderName { get; set; } = "";
    [Required, StringLength(120, MinimumLength = 2)] public string BankName { get; set; } = "";
    [Required, RegularExpression("^[0-9 -]{6,24}$")] public string AccountNumber { get; set; } = "";
    [Required, RegularExpression("^[A-Za-z]{4}0[A-Za-z0-9]{6}$")] public string IFSC { get; set; } = "";
    public BankAccountType AccountType { get; set; } = BankAccountType.Savings;
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
}

public sealed class BankBatchCreateForm
{
    public BankPaymentSourceType SourceType { get; set; }
    [Required] public DateOnly BatchDate { get; set; }
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
    public List<BankBatchCreateLineForm> Items { get; set; } = [];
    public IReadOnlyList<BankPayableOption> Payables { get; set; } = [];
}

public sealed class BankBatchCreateLineForm
{
    public Guid SourceRecordId { get; set; }
    public bool Selected { get; set; }
    public Guid BankAccountId { get; set; }
    [Range(typeof(decimal), "0", "9999999999999999.99")] public decimal Amount { get; set; }
}

public sealed class BankTemplateForm
{
    public Guid? TemplateId { get; set; }
    [Required, StringLength(40, MinimumLength = 2)] public string TemplateCode { get; set; } = "";
    [Required, StringLength(120, MinimumLength = 2)] public string BankName { get; set; } = "";
    public BankPaymentSourceType SourceType { get; set; }
    public BankExportFileFormat FileFormat { get; set; }
    [Required, StringLength(32)] public string EncodingName { get; set; } = "utf-8";
    [Required, StringLength(40)] public string DateFormat { get; set; } = "yyyy-MM-dd";
    [Required, StringLength(40)] public string AmountFormat { get; set; } = "0.00";
    [Required] public string ColumnMappingsJson { get; set; } = "[]";
    [Required] public string ResponseMappingsJson { get; set; } = "{}";
    [Required] public string SpecificationReference { get; set; } = "";
    [Required, RegularExpression("^[A-Fa-f0-9]{64}$")] public string SpecificationSha256 { get; set; } = "";
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
}

public sealed class BankTemplateEvidenceForm
{
    [Required] public Guid VersionId { get; set; }
    [Required] public IFormFile? Evidence { get; set; }
    [Required, RegularExpression("^[A-Fa-f0-9]{64}$")] public string ExpectedSha256 { get; set; } = "";
    [Required, StringLength(500, MinimumLength = 3)] public string Reason { get; set; } = "";
}

public sealed class BankResponseImportForm
{
    [Required] public Guid BatchId { get; set; }
    [Required] public Guid TemplateVersionId { get; set; }
    [Required] public IFormFile? File { get; set; }
}

public sealed class BankPaymentSettingsForm
{
    public bool RequireMakerChecker { get; set; } = true;
    public bool RequireSeparateResponseReviewer { get; set; } = true;
    [Range(1, 3650)] public int ArtifactRetentionDays { get; set; } = 365;
    [Required, RegularExpression("^[A-Z]{3}$")] public string CurrencyCode { get; set; } = "INR";
    [Required] public string ExpectedRowVersion { get; set; } = "";
}
