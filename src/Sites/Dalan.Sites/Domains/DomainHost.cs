using System.Globalization;
using System.Net;

namespace Dalan.Sites.Domains;

/// <summary>SITE-46: what an own domain may be.</summary>
public static class DomainHost
{
    private const int MaxLength = 253;
    private const int MaxLabel = 63;

    private static readonly IdnMapping Idn = new() { UseStd3AsciiRules = true };

    /// <summary>
    /// The host in lower case, punycode for Unicode names, with no last dot; or null with "bad_domain" or "dalan_domain".
    /// <paramref name="dalanHosts"/> are Dalan's own hosts: they and every name under them are refused.
    /// </summary>
    public static (string? Host, string? Error) Normalize(string? text, IEnumerable<string> dalanHosts)
    {
        var host = Clean(text);
        if (host is null) return (null, "bad_domain");
        foreach (var own in dalanHosts)
        {
            var dalan = own.Trim().TrimEnd('.').ToLowerInvariant();
            if (dalan.Length > 0 && (host == dalan || host.EndsWith("." + dalan, StringComparison.Ordinal))) return (null, "dalan_domain");
        }

        return (host, null);
    }

    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var host = text.Trim().TrimEnd('.');
        if (host.Length == 0 || IPAddress.TryParse(host, out _) || host.StartsWith('[')) return null;
        try
        {
            host = Idn.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (host.Length > MaxLength) return null;
        var labels = host.Split('.');
        if (labels.Length < 2 || labels.Any(label => !GoodLabel(label))) return null;
        if (labels[^1].All(char.IsAsciiDigit)) return null;
        return host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) ? null : host;
    }

    private static bool GoodLabel(string label) =>
        label.Length is > 0 and <= MaxLabel && label[0] != '-' && label[^1] != '-'
        && label.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>The host of a setting that is an address ("https://dalanet.ir") or a host ("dalans.ir:443"); empty when unset.</summary>
    public static string HostOf(string? setting)
    {
        if (string.IsNullOrWhiteSpace(setting)) return "";
        if (Uri.TryCreate(setting, UriKind.Absolute, out var url) && url.Host.Length > 0 && setting.Contains("://", StringComparison.Ordinal))
            return url.Host.ToLowerInvariant();
        return SitesOptions.HostOnly(setting.Trim()).ToLowerInvariant();
    }

    /// <summary>The name to type in a DNS panel: "@" for the zone itself, else the host without the zone.</summary>
    public static string Relative(string host, string zone) =>
        host == zone ? "@" : host.EndsWith("." + zone, StringComparison.Ordinal) ? host[..^(zone.Length + 1)] : host;

    /// <summary>A guess of the zone when DNS does not say: the last two labels.</summary>
    public static string GuessZone(string host)
    {
        var labels = host.Split('.');
        return string.Join('.', labels[^2..]);
    }

    /// <summary>The TXT record's full name.</summary>
    public static string TxtName(string host) => "_dalan." + host;
}
