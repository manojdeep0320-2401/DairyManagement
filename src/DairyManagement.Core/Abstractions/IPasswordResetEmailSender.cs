namespace DairyManagement.Core.Abstractions;

public interface IPasswordResetEmailSender
{
    Task SendAsync(string email, string resetLink, CancellationToken cancellationToken = default);
}
