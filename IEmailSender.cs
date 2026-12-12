using System.Net;
using System.Net.Mail;

namespace NextinGrc;

public sealed record EmailMessage(string To, string Subject, string Body);

/// <summary>Abstraction over "how an email leaves the system" (Strategy pattern + dependency injection).</summary>
public interface IEmailSender
{
    void Send(EmailMessage message);
}

/// <summary>Lab/demo sender: prints the email in the terminal, so no mail server is needed.</summary>
public sealed class ConsoleEmailSender : IEmailSender
{
    public void Send(EmailMessage message)
    {
        Console.WriteLine();
        Console.WriteLine("──────── EMAIL (console mode) ────────");
        Console.WriteLine($"To:      {message.To}");
        Console.WriteLine($"Subject: {message.Subject}");
        Console.WriteLine();
        Console.WriteLine(message.Body);
        Console.WriteLine("──────────────────────────────────────");
    }
}

/// <summary>Real sender over SMTP (for example Gmail with an app password).</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _user;
    private readonly string _password;
    private readonly string _from;

    public SmtpEmailSender(string host, int port, string user, string password, string from)
    {
        _host = host;
        _port = port;
        _user = user;
        _password = password;
        _from = from;
    }

    public void Send(EmailMessage message)
    {
        using var client = new SmtpClient(_host, _port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_user, _password),
        };
        using var mail = new MailMessage(_from, message.To, message.Subject, message.Body);
        client.Send(mail);
    }
}

/// <summary>Picks the sender from environment variables; falls back to the console sender.</summary>
public static class EmailSenderFactory
{
    public static IEmailSender Create()
    {
        var host = Environment.GetEnvironmentVariable("NEXTIN_SMTP_HOST");
        var user = Environment.GetEnvironmentVariable("NEXTIN_SMTP_USER");
        var pass = Environment.GetEnvironmentVariable("NEXTIN_SMTP_PASS");
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
            return new ConsoleEmailSender();

        int port = int.TryParse(Environment.GetEnvironmentVariable("NEXTIN_SMTP_PORT"), out var p) ? p : 587;
        var from = Environment.GetEnvironmentVariable("NEXTIN_SMTP_FROM") ?? user;
        return new SmtpEmailSender(host, port, user, pass, from);
    }
}
