using Microsoft.AspNetCore.DataProtection;

namespace Dalan.Host;

/// <summary>
/// OPS-26: the Data Protection keys (passkey sessions, site login tickets, file view links) are kept in
/// <c>Dalan:KeyFolder</c>, else in <c>$STATE_DIRECTORY/keys</c> (systemd), so a restart or a new release does not log everyone out. Empty: ASP.NET's default place.
/// </summary>
public static class KeyRing
{
    public const string ApplicationName = "Dalan";

    public static IServiceCollection AddKeyRing(this IServiceCollection services, IConfiguration configuration)
    {
        // The name, not the content root (a new release folder each deploy), ties the keys to this app.
        var protection = services.AddDataProtection().SetApplicationName(ApplicationName);
        var folder = configuration["Dalan:KeyFolder"];
        // systemd gives the unit's StateDirectory (/var/lib/dalan): the keys go there with no change to the unit.
        if (string.IsNullOrWhiteSpace(folder) && configuration["STATE_DIRECTORY"] is { Length: > 0 } state)
            folder = Path.Combine(state.Split(':')[0], "keys");
        if (string.IsNullOrWhiteSpace(folder)) return services;

        var directory = Directory.CreateDirectory(folder);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(directory.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        protection.PersistKeysToFileSystem(directory);
        return services;
    }
}
