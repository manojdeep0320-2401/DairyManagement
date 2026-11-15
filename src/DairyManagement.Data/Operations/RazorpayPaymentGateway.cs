using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Http.Json;
using DairyManagement.Core.Abstractions;
using DairyManagement.Core.Contracts;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

/// <summary>Razorpay Standard Checkout adapter. Provider payloads use only documented order, payment and refund APIs.</summary>
public sealed class RazorpayPaymentGateway(HttpClient http, IConfiguration configuration) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string KeyId => Required("KeyId");
    private string ApiSecret => Required("ApiSecret");
    private string WebhookSecret => Required("WebhookSecret");
    public string Name => "Razorpay";
    public string PublicKeyId => KeyId;

    public async Task<ProviderOrderResult> CreateOrderAsync(ProviderOrderRequest request, CancellationToken ct)
    {
        ValidateCurrency(request.CurrencyCode);
        if (string.IsNullOrWhiteSpace(request.Receipt) || request.Receipt.Length > 40) throw new ArgumentException("Razorpay order receipt must be 1–40 characters.");
        var minor = ToMinorUnits(request.Amount);
        using var response = await SendAsync(HttpMethod.Post, "orders", new RazorpayCreateOrder(minor, request.CurrencyCode,
            request.Receipt, request.Notes), ct);
        var result = await response.Content.ReadFromJsonAsync<RazorpayOrder>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Razorpay returned an empty order response.");
        if (string.IsNullOrWhiteSpace(result.Id) || result.Amount != minor || !string.Equals(result.Currency, request.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Razorpay order response did not match the server-calculated amount and currency.");
        return new ProviderOrderResult(result.Id, result.Amount, result.Currency);
    }

    public async Task<ProviderPaymentStatus?> GetPaymentAsync(string paymentId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paymentId) || paymentId.Length > 100) return null;
        using var response = await SendAsync(HttpMethod.Get, $"payments/{Uri.EscapeDataString(paymentId)}", null, ct);
        var payment = await response.Content.ReadFromJsonAsync<RazorpayPayment>(JsonOptions, ct);
        return payment is null ? null : new ProviderPaymentStatus(payment.Id, payment.OrderId, payment.Amount,
            payment.Currency, payment.Status, payment.CapturedAt is long seconds ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null);
    }

    public VerifiedGatewayWebhook VerifyWebhook(string rawBody, string signature, string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 120) throw new UnauthorizedAccessException("Missing Razorpay event id.");
        if (string.IsNullOrWhiteSpace(signature) || signature.Length != 64) throw new UnauthorizedAccessException("Invalid Razorpay webhook signature.");
        byte[] supplied;
        try { supplied = Convert.FromHexString(signature); }
        catch (FormatException) { throw new UnauthorizedAccessException("Invalid Razorpay webhook signature."); }
        var raw = Encoding.UTF8.GetBytes(rawBody);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(WebhookSecret));
        var expected = hmac.ComputeHash(raw);
        if (supplied.Length != expected.Length || !CryptographicOperations.FixedTimeEquals(supplied, expected))
            throw new UnauthorizedAccessException("Razorpay webhook signature verification failed.");
        using var document = JsonDocument.Parse(rawBody);
        var root = document.RootElement;
        var eventType = ReadString(root, "event") ?? throw new FormatException("Webhook event type is missing.");
        var paymentEntity = TryEntity(root, "payment");
        var orderEntity = TryEntity(root, "order");
        var refundEntity = TryEntity(root, "refund");
        var entity = paymentEntity ?? orderEntity ?? refundEntity;
        var orderId = ReadString(entity, "order_id") ?? ReadString(orderEntity, "id");
        var paymentId = refundEntity is not null ? ReadString(refundEntity, "payment_id") : ReadString(entity, "id");
        var refundId = refundEntity is null ? null : ReadString(refundEntity, "id");
        var amount = ReadInt64(entity, "amount");
        var currency = ReadString(entity, "currency");
        var hash = Convert.ToHexString(SHA256.HashData(raw));
        return new VerifiedGatewayWebhook(eventId, eventType, orderId, paymentId, refundId, amount, currency, hash);
    }

    public bool VerifyCheckoutSignature(string orderId, string paymentId, string signature)
    {
        if (string.IsNullOrWhiteSpace(orderId) || string.IsNullOrWhiteSpace(paymentId) || string.IsNullOrWhiteSpace(signature)) return false;
        byte[] supplied;
        try { supplied = Convert.FromHexString(signature); }
        catch (FormatException) { return false; }
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(ApiSecret));
        var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{orderId}|{paymentId}"));
        return supplied.Length == expected.Length && CryptographicOperations.FixedTimeEquals(supplied, expected);
    }

    public async Task<string> CreateRefundAsync(string paymentId, decimal amount, string receipt, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(paymentId)) throw new ArgumentException("A Razorpay payment id is required.");
        var minor = ToMinorUnits(amount);
        using var response = await SendAsync(HttpMethod.Post, $"payments/{Uri.EscapeDataString(paymentId)}/refund",
            new RazorpayCreateRefund(minor, receipt), ct);
        var refund = await response.Content.ReadFromJsonAsync<RazorpayRefund>(JsonOptions, ct)
            ?? throw new InvalidOperationException("Razorpay returned an empty refund response.");
        return refund.Id;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string relativeUrl, object? body, CancellationToken ct)
    {
        var secret = ApiSecret;
        using var request = new HttpRequestMessage(method, relativeUrl);
        var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{KeyId}:{secret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);
        if (body is not null) request.Content = JsonContent.Create(body, options: JsonOptions);
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            throw new HttpRequestException($"Razorpay request failed with HTTP {(int)response.StatusCode}.");
        }
        return response;
    }

    private string Required(string name) => configuration[$"Payments:Razorpay:{name}"]?.Trim() is { Length: > 0 } value
        ? value : throw new InvalidOperationException($"Configure Payments:Razorpay:{name} using a deployment secret before enabling checkout.");
    private static void ValidateCurrency(string currency)
    {
        if (!string.Equals(currency, "INR", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This Razorpay checkout adapter is configured for INR only.");
    }
    private static long ToMinorUnits(decimal amount)
    {
        if (amount <= 0 || decimal.Round(amount, 2, MidpointRounding.AwayFromZero) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be positive with two decimal places or less.");
        return checked((long)(amount * 100m));
    }
    private static JsonElement? TryEntity(JsonElement root, string key)
        => root.TryGetProperty("payload", out var payload) && payload.TryGetProperty(key, out var wrapper)
            && wrapper.TryGetProperty("entity", out var entity) ? entity : null;
    private static string? ReadString(JsonElement? element, string property)
        => element is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var member)
            && member.ValueKind == JsonValueKind.String ? member.GetString() : null;
    private static long? ReadInt64(JsonElement? element, string property)
        => element is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(property, out var member)
            && member.TryGetInt64(out var result) ? result : null;

    private sealed record RazorpayCreateOrder([property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("receipt")] string Receipt,
        [property: JsonPropertyName("notes")] IReadOnlyDictionary<string, string> Notes);
    private sealed record RazorpayCreateRefund([property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("receipt")] string Receipt);
    private sealed record RazorpayOrder([property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency);
    private sealed record RazorpayPayment([property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("order_id")] string OrderId,
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("captured_at")] long? CapturedAt);
    private sealed record RazorpayRefund([property: JsonPropertyName("id")] string Id);
}
