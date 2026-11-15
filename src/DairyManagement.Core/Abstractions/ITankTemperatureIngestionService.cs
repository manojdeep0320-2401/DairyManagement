using DairyManagement.Core.Contracts;

namespace DairyManagement.Core.Abstractions;

/// <summary>Future IoT adapter contract. Module 11 MVP currently records manual readings only.</summary>
public interface ITankTemperatureIngestionService
{
    Task<TankTemperatureReadingDetails> IngestAsync(string deviceId, Guid idempotencyKey, Guid tankId,
        decimal temperatureCelsius, DateTimeOffset measuredAtUtc, CancellationToken cancellationToken);
}
