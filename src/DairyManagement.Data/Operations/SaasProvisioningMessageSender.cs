using System.Net;
using System.Net.Mail;
using DairyManagement.Core.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

public sealed class SaasProvisioningMessageSender(IConfiguration configuration, IFarmerPortalSmsProvider smsProvider)
    : ISaasProvisioningMessageSender
{
    public async Task SendEmailVerificationAsync(string email, string dairyName, string code, CancellationToken ct)
    {
        var host = configuration["Email:Smtp:Host"];
        var from = configuration["Email:From"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            throw new InvalidOperationException("Configure SMTP before enabling public dairy registration.");
        var port = int.TryParse(configuration["Email:Smtp:Port"], out var configuredPort) ? configuredPort : 587;
        using var message = new MailMessage(from, email)
        {
            Subject = "Verify your DairyFlow registration",
            Body = $"Your verification code for {dairyName} is {code}. It expires in 15 minutes. If you did not request this, ignore this message.",
            IsBodyHtml = false
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = !string.Equals(configuration["Email:Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase),
            Credentials = string.IsNullOrWhiteSpace(configuration["Email:Smtp:Username"])
                ? CredentialCache.DefaultNetworkCredentials
                : new NetworkCredential(configuration["Email:Smtp:Username"], configuration["Email:Smtp:Password"])
        };
        await client.SendMailAsync(message, ct);
    }

    public Task<bool> SendMobileVerificationAsync(string mobile, string dairyName, string code, CancellationToken ct)
        => smsProvider.SendAsync(mobile, $"DairyFlow {dairyName} verification code: {code}. Expires in 15 minutes.", ct);
}
