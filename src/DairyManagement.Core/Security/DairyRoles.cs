namespace DairyManagement.Core.Security;

public static class DairyRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Owner = "Owner";
    public const string Manager = "Manager";
    public const string Collector = "Collector";
    public const string ChillingCentreOperator = "ChillingCentreOperator";
    public const string Worker = "Worker";
    public const string Supervisor = "Supervisor";
    public const string FarmerPortal = "FarmerPortal";
    public const string Veterinarian = "Veterinarian";
    public static readonly string[] All = [SuperAdmin, Owner, Manager, Collector, ChillingCentreOperator, Worker, Supervisor, Veterinarian];
}

public static class DairyPolicies
{
    public const string ManageUsers = "ManageUsers";
    public const string ManageTenants = "ManageTenants";
    public const string PlatformAdmin = "PlatformAdmin";
    public const string AccessTenant = "AccessTenant";
    public const string ManageFarmers = "ManageFarmers";
    public const string ManageCollectors = "ManageCollectors";
    public const string ManageRoutes = "ManageRoutes";
    public const string ManageVillages = "ManageVillages";
    public const string ManageAssignments = "ManageAssignments";
    public const string CreateMilkCollections = "CreateMilkCollections";
    public const string ViewMilkCollections = "ViewMilkCollections";
    public const string ManageMilkCollectionSettings = "ManageMilkCollectionSettings";
    public const string CorrectMilkCollections = "CorrectMilkCollections";
    public const string ReviewMilkCollectionCorrections = "ReviewMilkCollectionCorrections";
    public const string ApproveMilkCollectionCorrections = "ApproveMilkCollectionCorrections";
    public const string ManageMilkRateCharts = "ManageMilkRateCharts";
    public const string ViewFarmerLedger = "ViewFarmerLedger";
    public const string ManageFarmerSettlements = "ManageFarmerSettlements";
    public const string ManageFarmerAdvances = "ManageFarmerAdvances";
    public const string ManageInventory = "ManageInventory";
    public const string ManageQualitySettings = "ManageQualitySettings";
    public const string ViewQualitySettings = "ViewQualitySettings";
    public const string RecordFarmerPayments = "RecordFarmerPayments";
    public const string ViewDashboard = "ViewDashboard";
    public const string ViewReports = "ViewReports";
    public const string ExportReports = "ExportReports";
    public const string AccessChillingCentres = "AccessChillingCentres";
    public const string AccessWorkforce = "AccessWorkforce";
    public const string ManageExpenses = "ManageExpenses";
    public const string ViewDistribution = "ViewDistribution";
    public const string ManageDistribution = "ManageDistribution";
    public const string ManageDistributionDispatch = "ManageDistributionDispatch";
    public const string ApproveDistributionDispatch = "ApproveDistributionDispatch";
    public const string ConfirmDistributionDelivery = "ConfirmDistributionDelivery";
    public const string ManageDistributionReturns = "ManageDistributionReturns";
    public const string ManageDistributionFinance = "ManageDistributionFinance";
    public const string ViewLivestock = "ViewLivestock";
    public const string ManageLivestock = "ManageLivestock";
    public const string ConfirmLivestockClinicalRecord = "ConfirmLivestockClinicalRecord";
    public const string ClearLivestockWithdrawal = "ClearLivestockWithdrawal";
}
