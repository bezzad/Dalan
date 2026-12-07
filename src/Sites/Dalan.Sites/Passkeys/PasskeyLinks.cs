using Dalan.Admin.Contracts;
using Dalan.Sites.Contracts;
using Dalan.Sites.Login;
using Dalan.Sites.Names;
using Microsoft.Extensions.Options;
using QRCoder;

namespace Dalan.Sites.Passkeys;

/// <summary>SITE-31: the one-time link: "&lt;site address&gt;/.dalan/passkey/register#&lt;token&gt;". The token is in the part after "#", so no log keeps it.</summary>
internal sealed class PasskeyLinks(
    PasskeyStore store, ConsoleLocks locks, SiteBook book, SiteLogins logins, IAuditLog audit, IOptionsMonitor<SitesOptions> options,
    TimeProvider time) : IPasskeyLinks
{
    public async Task<(PasskeyLink? Link, PasskeyLinkError Error)> CreateAsync(
        long ownerUserId, string? site, string? proof, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (settings.Domain.Length == 0) return (null, PasskeyLinkError.SitesOff);
        var mine = await book.ListAsync(ownerUserId, cancellationToken);
        if (mine.Count == 0) return (null, PasskeyLinkError.NoSite);
        var name = string.IsNullOrWhiteSpace(site)
            ? (mine.FirstOrDefault(s => logins.ModeOf(s.Name) == LoginMode.Passkey) ?? mine[0]).Name
            : mine.FirstOrDefault(s => string.Equals(s.Name, site.Trim(), StringComparison.OrdinalIgnoreCase))?.Name;
        if (name is null) return (null, PasskeyLinkError.SiteNotFound);

        // SITE-60: once there is a passkey or a lock, only the computer's proof (or a passkey session, SITE-61) makes a link.
        var proven = await locks.ProofMatchesAsync(ownerUserId, proof, cancellationToken);
        if (!proven && await locks.NeedsProofAsync(ownerUserId, cancellationToken))
        {
            await audit.RecordAsync(ownerUserId, "site.passkey.link_refused", $"site {name}", proof is null ? "no proof" : "wrong proof", cancellationToken);
            return (null, PasskeyLinkError.ProofRequired);
        }

        var minutes = proven ? settings.PasskeyQrMinutes : settings.PasskeyLinkMinutes;
        var token = await store.NewLinkAsync(ownerUserId, name, cancellationToken, minutes);
        await audit.RecordAsync(ownerUserId, "site.passkey.link", $"site {name}", proven ? "computer's proof" : null, cancellationToken);
        var url = $"{settings.UrlOf(name)}{PasskeyGate.PagePath}/register#{token}";
        return (new PasskeyLink(name, url, time.GetUtcNow().AddMinutes(minutes), TerminalQr(url)), PasskeyLinkError.None);
    }

    /// <summary>AGT-36: a QR in half blocks with its quiet zone, light on a dark terminal.</summary>
    public static string TerminalQr(string text)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.L);
        return new AsciiQRCode(data).GetGraphicSmall(drawQuietZones: true, invert: true, endOfLine: "\n");
    }

    /// <summary>SITE-61: the QR of the device page; made here, black on white, so every camera reads it (rule 7).</summary>
    public static string Svg(string text)
    {
        using var data = QRCodeGenerator.GenerateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(4, "#000000", "#ffffff", true, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
