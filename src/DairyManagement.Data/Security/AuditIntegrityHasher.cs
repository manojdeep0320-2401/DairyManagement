using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DairyManagement.Core.Entities;

namespace DairyManagement.Data.Security;

internal static class AuditIntegrityHasher
{
    internal const string KeyId = "sha256-chain-v1";

    internal static string Compute(AuditEvent auditEvent, string? previousHash)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            previousHash,
            auditEvent.Id,
            auditEvent.TenantId,
            auditEvent.ActorUserId,
            auditEvent.ActorType,
            auditEvent.ModuleCode,
            auditEvent.EntityType,
            auditEvent.EntityId,
            auditEvent.Action,
            auditEvent.Outcome,
            auditEvent.OccurredAtUtc,
            auditEvent.CorrelationId,
            auditEvent.RequestId,
            auditEvent.Reason,
            auditEvent.SafeDetailsJson
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
