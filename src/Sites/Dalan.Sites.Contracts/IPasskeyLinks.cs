namespace Dalan.Sites.Contracts;

/// <summary>
/// SITE-31: a one-time link to add a passkey; <see cref="Url"/> holds the secret and is shown only to the owner. <see cref="Qr"/>:
/// the same link as a QR in text, for a terminal (AGT-36).
/// </summary>
public sealed record PasskeyLink(string Site, string Url, DateTimeOffset ExpiresAt, string? Qr = null);

public enum PasskeyLinkError
{
    None,

    /// <summary>Sites are off (no <c>Sites:Domain</c>).</summary>
    SitesOff,

    /// <summary>The owner has no site to put the link on.</summary>
    NoSite,

    /// <summary>The named site is not the owner's.</summary>
    SiteNotFound,

    /// <summary>SITE-60: the owner has a passkey or a console lock, and the call has no proof of the computer.</summary>
    ProofRequired,
}

/// <summary>SITE-31, SITE-60, TG-27: makes a one-time passkey link for a site owner (the CLI's door, and the owner's own bot).</summary>
public interface IPasskeyLinks
{
    /// <summary>
    /// A link on the named site of the owner's, else on the first site in mode passkey, else on the first site. Once the owner has
    /// a passkey or a lock, only with <paramref name="proof"/>, the proof of one of the owner's console locks (SITE-60).
    /// </summary>
    Task<(PasskeyLink? Link, PasskeyLinkError Error)> CreateAsync(long ownerUserId, string? site, string? proof, CancellationToken cancellationToken);
}
