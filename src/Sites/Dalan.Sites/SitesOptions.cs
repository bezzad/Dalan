namespace Dalan.Sites;

/// <summary>
/// Every Sites limit, section "Sites" of the settings. Starting values are in appsettings.json
/// (openspec change l2-site-tunnel, design.md); nothing here is a default.
/// </summary>
public sealed class SitesOptions
{
    /// <summary>
    /// The registered domain of the sites, for example "dalancloud.ir". Empty: sites are off.
    /// It may carry a port for local work ("localhost:5000"); the host match ignores it (SITE-08).
    /// </summary>
    public string Domain { get; set; } = "";

    /// <summary>The scheme of the printed site address: "https", or "http" in local work.</summary>
    public string Scheme { get; set; } = "";

    /// <summary>The address the agent connects to: a hostname, never an IP address (portability).</summary>
    public string TunnelUrl { get; set; } = "";

    public int MaxSitesPerBuilder { get; set; }
    public int MaxNameLength { get; set; }

    /// <summary>SITE-53: how many names one "which are free" question may ask about.</summary>
    public int MaxFreeNameChecks { get; set; }

    /// <summary>Comma separated names nobody may take.</summary>
    public string ReservedNames { get; set; } = "";

    public int RequestTimeoutSeconds { get; set; }
    public int MaxBodyMb { get; set; }
    public int MaxPendingPerAddress { get; set; }

    /// <summary>SITE-12: requests of one address that may wait in line after <see cref="MaxPendingPerAddress"/>.</summary>
    public int MaxQueuedPerAddress { get; set; }

    /// <summary>SITE-11: the most one streamed answer may carry in total.</summary>
    public int MaxAnswerMb { get; set; }

    /// <summary>SITE-22: the size of one part of a streamed answer, and how many parts may be on the way.</summary>
    public int StreamChunkKb { get; set; }

    public int StreamWindow { get; set; }
    public int SessionIdleSeconds { get; set; }
    public int PollTimeoutSeconds { get; set; }
    public int AccessCheckSeconds { get; set; }

    /// <summary>OPS-03: after the server's close frame, how long it waits for the agent to hang up before it cuts the connection.</summary>
    public int CloseWaitSeconds { get; set; }

    /// <summary>AGT-10: the folder of the agent files, next to the server file unless rooted. The deploy fills it.</summary>
    public string AgentFolder { get; set; } = "";

    /// <summary>SITE-43: the oldest agent that may open a session, for example "1.40.0". Empty: any.</summary>
    public string AgentMinVersion { get; set; } = "";

    /// <summary>SITE-44 (AGT-26): an agent installs an update after no visitor request for this long.</summary>
    public int AgentUpdateIdleSeconds { get; set; }

    /// <summary>SITE-44 (AGT-30): a new agent version must open its tunnel within this time, or the launcher goes back.</summary>
    public int AgentUpdateHealthSeconds { get; set; }

    /// <summary>ADM-31: a version is judged only after this many update reports.</summary>
    public int AgentHaltMinReports { get; set; }

    /// <summary>ADM-31: over this share of failed tries (failure, rollback, blocked) the version is no longer offered.</summary>
    public int AgentHaltFailurePercent { get; set; }

    /// <summary>NTF-18: the most security alerts the agent of one user may send in a day.</summary>
    public int AgentAlertsPerDay { get; set; }

    /// <summary>SITE-18: the host of demo links, for example "dalans.ir". Empty: demos are off.</summary>
    public string DemoHost { get; set; } = "";

    public int DemoHours { get; set; }
    public int DemoIdLength { get; set; }
    public int MaxDemosPerBuilder { get; set; }

    /// <summary>SITE-26: life of the login cookie of the proxy login on a site host.</summary>
    public int LoginCookieHours { get; set; }

    /// <summary>SITE-26: time a visitor has on Dalan's login and consent screen before the proxy starts the login again.</summary>
    public int LoginStateMinutes { get; set; }

    /// <summary>SITE-27: how many of the last requests of each site its owner can see in "Inspect traffic"; 1 to 500 (0 keeps none).</summary>
    public int TrafficRequests { get; set; }

    /// <summary>SITE-45: the most requests one answer of a site's requests gives (a page of the app's Requests card).</summary>
    public int TrafficPageSize { get; set; }

    /// <summary>SITE-31: life of a one-time link to add a passkey.</summary>
    public int PasskeyLinkMinutes { get; set; }

    /// <summary>SITE-61, SITE-62: life of the device page's QR link, of a link made with the computer's proof, and of a computer's approval code.</summary>
    public int PasskeyQrMinutes { get; set; }

    /// <summary>SITE-32: life of the passkey session cookie on a site host.</summary>
    public int PasskeyLoginHours { get; set; }

    /// <summary>SITE-36: how old the passkey check may be on a fresh path of a site.</summary>
    public int PasskeyFreshMinutes { get; set; }

    /// <summary>SITE-34: POST calls under /.dalan/passkey per visitor address per minute.</summary>
    public int PasskeyCallsPerMinute { get; set; }

    /// <summary>SITE-30: time between the challenge and the signed answer of one passkey ceremony.</summary>
    public int PasskeyStateMinutes { get; set; }

    /// <summary>SITE-39: how old the owner's Dalan login may be to add a passkey with "Add this device".</summary>
    public int PasskeyAddLoginMinutes { get; set; }

    /// <summary>SITE-54: life of the device mark of a browser that used a passkey on a site host.</summary>
    public int PasskeyDeviceDays { get; set; }

    /// <summary>SITE-64: how long the link of a bot's passkey check works.</summary>
    public int BotPasskeyCheckMinutes { get; set; }

    /// <summary>SITE-65: how long the one-time code back to Dalan works.</summary>
    public int BotPasskeyCodeSeconds { get; set; }

    /// <summary>SITE-30: the relying party id of the passkeys: the host of <see cref="Domain"/>.</summary>
    public string PasskeyRpId => HostOnly(Domain).ToLowerInvariant();

    /// <summary>SITE-46: own domains (custom hosts) of sites; false: none is added, checked, routed or given a certificate.</summary>
    public bool CustomDomainsEnabled { get; set; }

    /// <summary>SITE-46: the most own domains one site may have.</summary>
    public int CustomDomainsPerSite { get; set; }

    /// <summary>SITE-51: how often an active own domain is checked again.</summary>
    public int CustomDomainRecheckHours { get; set; }

    /// <summary>SITE-48: checks of own domains per user per minute.</summary>
    public int CustomDomainChecksPerMinute { get; set; }

    /// <summary>SITE-48: the time one DNS lookup or certificate check may take.</summary>
    public int CustomDomainLookupSeconds { get; set; }

    /// <summary>SITE-48: comma separated DNS servers for the checks, for example "1.1.1.1,8.8.8.8". Empty: the server's own.</summary>
    public string CustomDomainDnsServers { get; set; } = "";

    /// <summary>SITE-48: "host:port" of the front proxy for the certificate check, for example "127.0.0.1:443". Empty: not checked.</summary>
    public string CertificateProbe { get; set; } = "";

    public long MaxBodyBytes => MaxBodyMb * 1024L * 1024L;

    public long MaxAnswerBytes => MaxAnswerMb * 1024L * 1024L;

    /// <summary>A host setting without its port: "localhost:5000" gives "localhost".</summary>
    public static string HostOnly(string value)
    {
        var colon = value.LastIndexOf(':');
        return colon < 0 ? value : value[..colon];
    }

    /// <summary>The public address of a site.</summary>
    public string UrlOf(string name) => $"{Scheme}://{name}.{Domain}";

    /// <summary>The public address of a demo.</summary>
    public string DemoUrlOf(string id) => $"{Scheme}://{DemoHost}/{id}/";
}
