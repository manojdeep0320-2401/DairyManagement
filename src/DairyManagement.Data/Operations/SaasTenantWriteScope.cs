using DairyManagement.Core.Abstractions;

namespace DairyManagement.Data.Operations;

public sealed class SaasTenantWriteScope : ISaasTenantWriteScope
{
    private Guid? _tenantId;
    private int _platformDepth;
    public Guid? TenantId => _tenantId;
    public bool IsPlatformOperation => _platformDepth > 0;

    public IDisposable EnterTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("A tenant is required.", nameof(tenantId));
        var prior = _tenantId;
        _tenantId = tenantId;
        return new Scope(() => _tenantId = prior);
    }

    public IDisposable EnterPlatformOperation()
    {
        _platformDepth++;
        return new Scope(() => _platformDepth--);
    }

    private sealed class Scope(Action exit) : IDisposable
    {
        private Action? _exit = exit;
        public void Dispose() => Interlocked.Exchange(ref _exit, null)?.Invoke();
    }
}
