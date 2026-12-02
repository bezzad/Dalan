using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using DnsClient;
using DnsClient.Protocol;
using Microsoft.Extensions.Options;

namespace Dalan.Sites.Domains;

/// <summary>SITE-48: what DNS says of a host: the CNAME chain of its A lookup and its IPv4 addresses.</summary>
public sealed record HostRecords(IReadOnlyList<string> Cnames, IReadOnlyList<IPAddress> Addresses);

/// <summary>SITE-48: the DNS questions of the own domain check. Null means DNS did not answer (never a no).</summary>
public interface IDomainLookup
{
    /// <summary>The texts of the TXT records of <paramref name="name"/>; empty when there are none.</summary>
    Task<IReadOnlyList<string>?> TxtAsync(string name, CancellationToken cancellationToken);

    Task<HostRecords?> AddressAsync(string host, CancellationToken cancellationToken);

    /// <summary>The zone of the host: the host or the nearest name above it with its own SOA record.</summary>
    Task<string?> ZoneAsync(string host, CancellationToken cancellationToken);
}

/// <summary>SITE-48: true when the front proxy gives the host a valid HTTPS certificate.</summary>
public interface ICertificateProbe
{
    Task<bool> ReadyAsync(string host, CancellationToken cancellationToken);
}

/// <summary>SITE-48: asks DNS with DnsClient, with no cache, so a new record is seen at once.</summary>
internal sealed class DnsLookup(IOptionsMonitor<SitesOptions> options) : IDomainLookup
{
    public async Task<IReadOnlyList<string>?> TxtAsync(string name, CancellationToken cancellationToken)
    {
        var answer = await AskAsync(name, QueryType.TXT, cancellationToken);
        return answer?.Answers.TxtRecords().Select(record => string.Concat(record.Text)).ToList();
    }

    public async Task<HostRecords?> AddressAsync(string host, CancellationToken cancellationToken)
    {
        var answer = await AskAsync(host, QueryType.A, cancellationToken);
        if (answer is null) return null;
        return new HostRecords(
            [.. answer.Answers.CnameRecords().Select(record => Plain(record.CanonicalName.Value))],
            [.. answer.Answers.ARecords().Select(record => record.Address)]);
    }

    public async Task<string?> ZoneAsync(string host, CancellationToken cancellationToken)
    {
        var labels = host.Split('.');
        for (var i = 0; i < labels.Length - 1; i++)
        {
            var name = string.Join('.', labels[i..]);
            var answer = await AskAsync(name, QueryType.SOA, cancellationToken);
            if (answer is null) return null;
            if (answer.Answers.SoaRecords().Any(record => Plain(record.DomainName.Value) == name)) return name;
        }

        return null;
    }

    /// <summary>The answer, also an empty one for a name that does not exist; null when DNS did not answer.</summary>
    private async Task<IDnsQueryResponse?> AskAsync(string name, QueryType type, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var servers = settings.CustomDomainDnsServers.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(text => IPAddress.TryParse(text, out var address) ? address : null).OfType<IPAddress>().ToArray();
        var setup = servers.Length > 0 ? new LookupClientOptions(servers) : new LookupClientOptions();
        setup.UseCache = false;
        setup.Timeout = TimeSpan.FromSeconds(Math.Max(1, settings.CustomDomainLookupSeconds));
        setup.Retries = 1;
        setup.ThrowDnsErrors = false;
        setup.ContinueOnDnsError = false;
        var lookup = new LookupClient(setup);
        try
        {
            var answer = await lookup.QueryAsync(name, type, QueryClass.IN, cancellationToken);
            return !answer.HasError || answer.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain ? answer : null;
        }
        catch (DnsResponseException)
        {
            return null;
        }
    }

    private static string Plain(string name) => name.TrimEnd('.').ToLowerInvariant();
}

/// <summary>
/// SITE-48: a TLS handshake to the front proxy (<see cref="SitesOptions.CertificateProbe"/>) with the host as the server
/// name, checked as a browser would. It also makes the front proxy get the certificate on its first visit (OPS-15).
/// </summary>
internal sealed class CertificateProbe(IOptionsMonitor<SitesOptions> options) : ICertificateProbe
{
    public async Task<bool> ReadyAsync(string host, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        if (settings.CertificateProbe.Length == 0) return true;
        var colon = settings.CertificateProbe.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(settings.CertificateProbe.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var port))
            return false;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, settings.CustomDomainLookupSeconds)));
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(settings.CertificateProbe[..colon], port, limit.Token);
            await using var tls = new SslStream(tcp.GetStream());
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, limit.Token);
            return true;
        }
        catch (AuthenticationException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false; // Over the time limit.
        }
    }
}
