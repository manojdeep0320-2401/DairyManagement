using System.Net;
using System.Net.Mail;
using DairyManagement.Core.Abstractions;
using Microsoft.Extensions.Configuration;

namespace DairyManagement.Data.Operations;

public sealed class SmtpSaasBillingNotifier(IConfiguration configuration) : ISaasBillingNotifier
{
    public async Task SendAsync(string email, string dairyName, string subject, string message, CancellationToken ct)
    {
        var host = configuration["Email:Smtp:Host"];
        var from = configuration["Email:From"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            throw new InvalidOperationException("Configure SMTP before sending SaaS trial and renewal notices.");
        var port = int.TryParse(configuration["Email:Smtp:Port"], out var configuredPort) ? configuredPort : 587;
        using var mail = new MailMessage(from, email)
        {
            Subject = subject,
            Body = $"Hello {dairyName},\n\n{message}\n\nManage your subscription from the DairyFlow billing page.",
            IsBodyHtml = false
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = !string.Equals(configuration["Email:Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase),
            Credentials = string.IsNullOrWhiteSpace(configuration["Email:Smtp:Username"])
                ? CredentialCache.DefaultNetworkCredentials
                : new NetworkCredential(configuration["Email:Smtp:Username"], configuration["Email:Smtp:Password"])
        };
        await client.SendMailAsync(mail, ct);
    }
}
