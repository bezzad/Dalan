namespace Dalan.Sites.Contracts;

/// <summary>
/// SITE-64, SITE-65: a bot's passkey check (REL-69, REL-70). Dalan's passkeys live on the sites domain, so the check runs on one
/// of the owner's sites in mode passkey, with the owner's own passkeys, and comes back to Dalan with a one-time code.
/// </summary>
public interface IBotPasskeyChecks
{
    /// <summary>
    /// The site where the owner's check runs: <paramref name="linkedSite"/> when it is the owner's and in mode passkey, else the
    /// owner's first site in mode passkey; null when there is none or the owner has no passkey.
    /// </summary>
    Task<string?> SiteOfAsync(long ownerUserId, string? linkedSite, CancellationToken cancellationToken);

    /// <summary>
    /// The address of a new check on that site, or null when there is no such site or <paramref name="returnPath"/> is not a path of
    /// Dalan. <paramref name="fresh"/>: the passkey session must be at most Sites:PasskeyFreshMinutes old (on, off).
    /// </summary>
    Task<string?> StartAsync(long ownerUserId, long botId, string? linkedSite, string returnPath, bool fresh, CancellationToken cancellationToken);

    /// <summary>True once, for the code of a check of this owner and bot, while it lives.</summary>
    Task<bool> RedeemAsync(long ownerUserId, long botId, string? code, CancellationToken cancellationToken);
}
