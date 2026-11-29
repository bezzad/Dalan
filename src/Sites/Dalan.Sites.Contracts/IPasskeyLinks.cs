namespace Dalan.Sites.Contracts;

/// <summary>SITE-31: a one-time link to add a passkey; <see cref="Url"/> holds the secret and is shown only to the owner.</summary>
public sealed record PasskeyLink(string Site, string Url, DateTimeOffset ExpiresAt);

public enum PasskeyLinkError
{
    None,

    /// <summary>Sites are off (no <c>Sites:Domain</c>).</summary>
    SitesOff,

    /// <summary>The owner has no site to put the link on.</summary>
    NoSite,

    /// <summary>The named site is not the owner's.</summary>
    SiteNotFound,
}

/// <summary>SITE-31, TG-27: makes a one-time passkey link for a site owner (the CLI's door, and the owner's own bot).</summary>
public interface IPasskeyLinks
{
    /// <summary>A link on the named site of the owner's, else on the first site in mode passkey, else on the first site.</summary>
    Task<(PasskeyLink? Link, PasskeyLinkError Error)> CreateAsync(long ownerUserId, string? site, CancellationToken cancellationToken);
}
