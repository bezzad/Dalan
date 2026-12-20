using System.Globalization;
using Dalan.Sites.Contracts;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-56: what the owner sets on an app. The type is set once, at creation.</summary>
internal sealed record AppFields(string Name, string? Description, string[] RedirectUris, string[] PostLogoutRedirectUris, string[] Scopes);

/// <summary>AUTH-56: an app's logo as it is kept: the bytes and their type (from the bytes, never from the caller).</summary>
internal sealed record LogoRow(byte[] Logo, string LogoType);

/// <summary>
/// AUTH-56: Login with Dalan apps that are not Dalan sites: their kinds, types, ids, return addresses and logos. A return
/// address is matched as an exact string (RFC 9700 4.1.3); a loopback <c>http</c> address takes any port (RFC 8252 7.3).
/// </summary>
internal static class OAuthApps
{
    public const string Site = "site";
    public const string App = "app";
    public const string Confidential = "confidential";
    public const string Public = "public";
    public const string IdPrefix = "dln_";

    private static readonly string[] LoopbackHosts = ["127.0.0.1", "[::1]", "localhost"];

    /// <summary>AUTH-56: Dalan's own address of an app's logo (no other host, rule 7).</summary>
    public static string LogoPath(string clientId) => $"/oauth/apps/{Uri.EscapeDataString(clientId)}/logo";

    /// <summary>
    /// AUTH-40, AUTH-56: the client of this id when it can log people in now: an app by its own row; a site client only
    /// while its site is still its owner's (Sites is asked at each use).
    /// </summary>
    public static async Task<ClientRow?> LiveAsync(OAuthStore store, ISiteDirectory sites, string clientId, CancellationToken cancellationToken)
    {
        var client = await store.FindClientAsync(clientId, cancellationToken);
        if (client is null || client.IsApp) return client;
        return (await sites.FindAsync(clientId, cancellationToken))?.OwnerUserId == client.OwnerUserId ? client : null;
    }

    /// <summary>AUTH-74: the rule of a registered address in words, for a refusal.</summary>
    public const string AddressRule =
        "write the full URL with its path, starting with https:// (http:// only on 127.0.0.1, [::1] or localhost, for tests), "
        + "with no #fragment, no user@ part and no spaces. Dalan matches it exactly, so the path and the end slash must be the same as your app sends.";

    /// <summary>
    /// AUTH-56: an address an app may register: <c>https://</c>, or <c>http://</c> on a loopback host (127.0.0.1, [::1],
    /// localhost); plain printable characters, no fragment, no user part.
    /// </summary>
    public static bool IsValidAddress(string? address)
    {
        if (string.IsNullOrEmpty(address) || address.Length > 2000 || !address.All(ReturnAddress.IsPlain)) return false;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.UserInfo.Length > 0 || uri.Host.Length == 0) return false;
        if (address.StartsWith("https://", StringComparison.Ordinal)) return uri.Scheme == Uri.UriSchemeHttps;
        return Loopback(address) is not null && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
    }

    /// <summary>
    /// AUTH-56: the asked address is one of the registered ones, as an exact string; a loopback address also with any port
    /// (the same host and the same path and query).
    /// </summary>
    public static bool Matches(string? asked, string[] registered)
    {
        if (!IsValidAddress(asked)) return false;
        if (registered.Contains(asked!, StringComparer.Ordinal)) return true;
        if (Loopback(asked!) is not { } mine) return false;
        return registered.Any(address => Loopback(address) is { } theirs && theirs == mine);
    }

    /// <summary>The scheme and host of an address, for the person to see where the login goes back (for example https://levelwise.example).</summary>
    public static string Origin(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : address;

    /// <summary>A loopback <c>http</c> address without its port: (host, the rest); null when it is not one.</summary>
    private static (string Host, string Path)? Loopback(string address)
    {
        const string Http = "http://";
        if (!address.StartsWith(Http, StringComparison.Ordinal)) return null;
        var after = address[Http.Length..];
        var host = LoopbackHosts.FirstOrDefault(h => after.StartsWith(h, StringComparison.Ordinal));
        if (host is null) return null;
        var rest = after[host.Length..];
        if (rest.StartsWith(':'))
        {
            var digits = rest[1..].TakeWhile(char.IsAsciiDigit).Count();
            if (digits is 0 or > 5 || !int.TryParse(rest.AsSpan(1, digits), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                || port is < 1 or > 65535)
            {
                return null;
            }

            rest = rest[(1 + digits)..];
        }

        return rest.Length == 0 || rest[0] is '/' or '?' ? (host, rest) : null;
    }

    /// <summary>AUTH-56: the type from the first bytes, never from the caller. No SVG: it can hold a script.</summary>
    public static string? LogoType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
        if (bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }
}
