namespace Dalan.Notification.Contracts;

/// <summary>NTF-10: the only way a service sends an email. The provider behind it is a setting.</summary>
public interface IEmailSender
{
    /// <summary>False when no provider is set: the login screen then hides email login (AUTH-16).</summary>
    bool IsOn { get; }

    /// <summary>Sends a login code to an address in lower case. False when the email could not be sent.</summary>
    Task<bool> SendLoginCodeAsync(string email, string code, CancellationToken cancellationToken);

    /// <summary>AUTH-49: the link that proves an address. The only email an unproven address ever gets.</summary>
    Task<bool> SendVerifyLinkAsync(string email, string link, CancellationToken cancellationToken);

    /// <summary>NTF-15: a security alert with its revoke link, when no push device took it.</summary>
    Task<bool> SendAlertAsync(string email, string title, string text, string link, CancellationToken cancellationToken);
    /// <summary>A support verification link, or a reply and conversation link, sent as Dalan Support.</summary>
    Task<bool> SendSupportAsync(string email, string? reply, string link, CancellationToken cancellationToken);
}
