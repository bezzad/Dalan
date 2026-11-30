using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dalan.Host.Tests;

public sealed class KeyRingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dalan-keys-" + Guid.NewGuid().ToString("N"));

    /// <summary>A server process: its own container, its own content root (a release folder).</summary>
    private static string Server(string keyFolder, string release, Func<IDataProtector, string> use)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Dalan:KeyFolder"] = keyFolder })
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { ContentRootPath = release });
        services.AddDataProtection(); // as the services do (Sites, Relay)
        services.AddKeyRing(configuration);
        using var provider = services.BuildServiceProvider();
        return use(provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("Sites.Passkey"));
    }

    [Fact]
    [Trait("Rule", "OPS-26")]
    public void OPS26_a_cookie_survives_a_restart_into_a_new_release()
    {
        var cookie = Server(_folder, "/opt/dalan/releases/a", p => p.Protect("ticket"));

        Assert.Equal("ticket", Server(_folder, "/opt/dalan/releases/b", p => p.Unprotect(cookie)));
        Assert.NotEmpty(Directory.GetFiles(_folder, "*.xml"));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(_folder));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
