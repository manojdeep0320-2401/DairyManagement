namespace DairyManagement.Core.Security;

/// <summary>Declares the plan feature required to execute an MVC/API endpoint.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class SaasFeatureAttribute(string featureCode) : Attribute
{
    public string FeatureCode { get; } = string.IsNullOrWhiteSpace(featureCode)
        ? throw new ArgumentException("A feature code is required.", nameof(featureCode))
        : featureCode.Trim().ToUpperInvariant();
}
