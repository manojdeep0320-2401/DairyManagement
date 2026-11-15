using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

public interface IMilkQualityService
{
    Task<IReadOnlyList<MilkQualityCollectionDetails>> SearchAsync(DateOnly? from, DateOnly? to, Guid? farmerId,
        bool? unresolvedOnly, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyList<MilkQualityAlertDetails>> SearchAlertsAsync(DateOnly? from, DateOnly? to, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<MilkQualityCollectionDetails?> GetCollectionAsync(Guid collectionId, CancellationToken cancellationToken);
    Task<Guid?> GetCollectionIdForSampleAsync(Guid sampleId, CancellationToken cancellationToken);
    Task<MilkQualitySampleDetails> CreateSampleAsync(CreateMilkQualitySampleRequest request, CancellationToken cancellationToken);
    Task<MilkQualityTestAttemptDetails> RecordTestAsync(Guid sampleId, RecordMilkQualityTestRequest request, CancellationToken cancellationToken);
    Task<MilkAdulterationTestDetails> RecordAdulterationTestAsync(Guid sampleId, Guid testAttemptId,
        RecordMilkAdulterationTestRequest request, CancellationToken cancellationToken);
    Task<MilkQualityRetestDetails> RequestRetestAsync(Guid sampleId, RequestMilkRetestRequest request, CancellationToken cancellationToken);
    Task<MilkQualityRetestDetails> ReviewRetestAsync(Guid requestId, ReviewMilkRetestRequest request, CancellationToken cancellationToken);
    Task<MilkQualityDecisionDetails> RecordDecisionAsync(Guid collectionId, RecordMilkQualityDecisionRequest request, CancellationToken cancellationToken);
    Task<bool> PriceAcceptedDecisionAsync(Guid collectionId, CancellationToken cancellationToken);
}
