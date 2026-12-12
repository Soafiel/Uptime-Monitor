using System.Net;
using System.Net.Mail;
using System.Text;

namespace Monitor.Notifier;

public sealed class EmailChannel(EmailOptions options) : INotificationChannel
{
    public string Name => "Email";

    public async Task SendAsync(Notification n, CancellationToken ct)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(options.From),
            Subject = Subject(n),
            Body = Html(n),
            IsBodyHtml = true
        };

        var recipients = (options.To ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var recipient in recipients)
            message.To.Add(recipient);

        using var client = new SmtpClient(options.Host!, options.Port)
        {
            EnableSsl = options.UseSsl,
            Timeout = 10000
        };

        if (!string.IsNullOrWhiteSpace(options.User))
            client.Credentials = new NetworkCredential(options.User, options.Password);

        await client.SendMailAsync(message, ct);
    }

    private static string Subject(Notification n) => n.Kind switch
    {
        NotificationKind.Down => $"[DOWN] {n.Monitor}",
        NotificationKind.Recovered => $"[UP] {n.Monitor}",
        NotificationKind.SslExpiring => $"[SSL] {n.Monitor}",
        _ => "[TEST] Uptime Monitor"
    };

    private static string Html(Notification n)
    {
        var color = MessageFormat.Color(n);
        var sb = new StringBuilder();
        sb.Append("<div style=\"font-family:Arial,sans-serif;max-width:560px\">");
        sb.Append($"<div style=\"border-left:6px solid {color};padding:12px 16px;background:#f6f8fa\">");
        sb.Append($"<h2 style=\"margin:0 0 6px\">{WebUtility.HtmlEncode(MessageFormat.Title(n))}</h2>");
        sb.Append($"<p style=\"margin:0\">{WebUtility.HtmlEncode(MessageFormat.Description(n))}</p>");
        sb.Append("</div>");
        sb.Append("<table style=\"margin-top:16px;border-collapse:collapse;width:100%\">");

        foreach (var (name, value) in MessageFormat.Fields(n))
        {
            sb.Append("<tr>");
            sb.Append($"<td style=\"padding:6px 12px 6px 0;color:#57606a\">{WebUtility.HtmlEncode(name)}</td>");
            sb.Append($"<td style=\"padding:6px 0\">{WebUtility.HtmlEncode(value)}</td>");
            sb.Append("</tr>");
        }

        sb.Append("</table></div>");
        return sb.ToString();
    }
}
