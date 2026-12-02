namespace Dalan.Notification.Contracts;

/// <summary>
/// NTF-15: what an alert says, and the link that ends the sessions it is about: a path on this site like "/revoke#..."
/// or a whole address like "https://pc.dalans.ir/.console/revoke#...".
/// </summary>
public sealed record SecurityAlert(string Title, string Text, string Link);

/// <summary>NTF-15: a security alert to the owner. Not an inbox notice, never an SMS.</summary>
public interface ISecurityAlerts
{
    /// <summary>Returns at once. The push (NTF-06), and the email when no device takes it (NTF-10), run in the background.</summary>
    void Send(long userId, SecurityAlert alert);
}
