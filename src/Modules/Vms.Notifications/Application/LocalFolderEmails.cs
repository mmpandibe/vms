using Microsoft.Extensions.Configuration;
using Vms.Contracts;

namespace Vms.Notifications.Application;

/// <summary>Development: writes emails to a local folder, so nothing is sent to anyone.</summary>
internal sealed class LocalFolderEmails(IConfiguration configuration, TimeProvider clock) : IEmails
{
    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        var setting = configuration["Mail:Folder"];
        if (string.IsNullOrEmpty(setting))
        {
            throw new InvalidOperationException("No email service is set up.");
        }

        var folder = Environment.ExpandEnvironmentVariables(setting);
        Directory.CreateDirectory(folder);
        var name = $"{clock.GetUtcNow():yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.txt";
        await File.WriteAllTextAsync(Path.Combine(folder, name), $"To: {message.To}\nSubject: {message.Subject}\n\n{message.Text}\n", ct);
    }
}
