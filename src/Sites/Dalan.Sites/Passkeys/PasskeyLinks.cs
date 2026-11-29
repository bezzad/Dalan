using Dalan.Admin.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.Login;
using Dalan.Sites.Names;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Passkeys;

/// <summary>SITE-31: the one-time link: "&lt;site address&gt;/.dalan/passkey/register#&lt;token&gt;". The token is in the part after "#", so no log keeps it.</summary>
internal sealed class PasskeyLinks(
    PasskeyStore store, SiteBook book, SiteLogins logins, IAuditLog audit, IOptionsMonitor<SitesOptions> options, TimeProvider time) : IPasskeyLinks
{
    public async Task<(PasskeyLink? Link, PasskeyLinkError Error)> CreateAsync(long ownerUserId, string? site, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (settings.Domain.Length == 0) return (null, PasskeyLinkError.SitesOff);
        var mine = await book.ListAsync(ownerUserId, cancellationToken);
        if (mine.Count == 0) return (null, PasskeyLinkError.NoSite);
        var name = string.IsNullOrWhiteSpace(site)
            ? (mine.FirstOrDefault(s => logins.ModeOf(s.Name) == LoginMode.Passkey) ?? mine[0]).Name
            : mine.FirstOrDefault(s => string.Equals(s.Name, site.Trim(), StringComparison.OrdinalIgnoreCase))?.Name;
        if (name is null) return (null, PasskeyLinkError.SiteNotFound);

        var token = await store.NewLinkAsync(ownerUserId, name, cancellationToken);
        await audit.RecordAsync(ownerUserId, "site.passkey.link", $"site {name}", null, cancellationToken);
        var expires = time.GetUtcNow().AddMinutes(settings.PasskeyLinkMinutes);
        return (new PasskeyLink(name, $"{settings.UrlOf(name)}{PasskeyGate.PagePath}/register#{token}", expires), PasskeyLinkError.None);
    }
}
