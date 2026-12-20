using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-42, AUTH-73: one public key of the JWKS: EC (crv, x, y) or RSA (n, e). Never the private part.</summary>
internal sealed record JwkJson(
    string Kty, string Kid, string Use, string Alg,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Crv = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? X = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Y = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? N = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? E = null);

internal sealed record JwksJson(JwkJson[] Keys);

/// <summary>
/// AUTH-42: the root ES256 key, from Identity:OAuthSigningKey (PKCS#8, PEM or base64), or a temporary one that dies with the
/// process. AUTH-43, AUTH-65: the key of the per-site user ids and the key that seals rotated keys are made from it once; it
/// signs Dalan's session tokens and the first ID tokens. Rotation (<see cref="SigningKeys"/>) never changes it.
/// </summary>
internal sealed partial class OAuthKey : IDisposable
{
    private readonly ECDsa _ecdsa;
    private readonly byte[] _subjectKey;
    private readonly byte[] _sealKey;

    public OAuthKey(IOptions<IdentityOptions> options, ILogger<OAuthKey> logger)
    {
        var text = options.Value.OAuthSigningKey?.Trim();
        if (string.IsNullOrEmpty(text) && KeyFile(options.Value) is { } file) text = ReadOrMake(file, logger);
        if (string.IsNullOrEmpty(text))
        {
            _ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            LogTemporaryKey(logger);
        }
        else
        {
            _ecdsa = ECDsa.Create();
            if (text.Contains("-----BEGIN", StringComparison.Ordinal)) _ecdsa.ImportFromPem(text);
            else _ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(text), out _);
            if (_ecdsa.KeySize != 256)
                throw new InvalidOperationException("Identity:OAuthSigningKey must be a P-256 (ES256) private key.");
        }

        var parameters = _ecdsa.ExportParameters(includePrivateParameters: true);
        _subjectKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, parameters.D!, outputLength: 32, info: Encoding.UTF8.GetBytes("dalan:oauth-sub"));
        _sealKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, parameters.D!, outputLength: 32, info: Encoding.UTF8.GetBytes("dalan:oauth-keys"));
        CryptographicOperations.ZeroMemory(parameters.D!);
        Kid = Thumbprint(parameters);
        Key = new ECDsaSecurityKey(_ecdsa) { KeyId = Kid };
    }

    public ECDsaSecurityKey Key { get; }

    /// <summary>RFC 7638 thumbprint of the root key.</summary>
    public string Kid { get; }

    /// <summary>AUTH-65: the AES key that seals rotated private keys in the database.</summary>
    internal ReadOnlySpan<byte> SealKey => _sealKey;

    /// <summary>RFC 7638: the thumbprint of a P-256 public key is its id, so a new key gets a new id by itself.</summary>
    public static string Thumbprint(ECParameters parameters)
    {
        var x = Base64Url.EncodeToString(parameters.Q.X);
        var y = Base64Url.EncodeToString(parameters.Q.Y);
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $$"""{"crv":"P-256","kty":"EC","x":"{{x}}","y":"{{y}}"}"""))));
    }

    /// <summary>AUTH-73, RFC 7638: the thumbprint of an RSA public key.</summary>
    public static string Thumbprint(RSAParameters parameters)
    {
        var e = Base64Url.EncodeToString(parameters.Exponent);
        var n = Base64Url.EncodeToString(parameters.Modulus);
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $$"""{"e":"{{e}}","kty":"RSA","n":"{{n}}"}"""))));
    }

    /// <summary>The public part of a key as a JWK; never the private part.</summary>
    public static JwkJson Jwk(AsymmetricSecurityKey key)
    {
        if (key is RsaSecurityKey rsa)
        {
            var p = rsa.Rsa.ExportParameters(includePrivateParameters: false);
            return new JwkJson("RSA", key.KeyId, "sig", SecurityAlgorithms.RsaSha256,
                N: Base64Url.EncodeToString(p.Modulus), E: Base64Url.EncodeToString(p.Exponent));
        }

        var q = ((ECDsaSecurityKey)key).ECDsa.ExportParameters(includePrivateParameters: false).Q;
        return new JwkJson("EC", key.KeyId, "sig", SecurityAlgorithms.EcdsaSha256, "P-256", Base64Url.EncodeToString(q.X),
            Base64Url.EncodeToString(q.Y));
    }

    /// <summary>AUTH-43: the user's id for one site: stable, and two sites cannot match their users. Never the phone or the real id.</summary>
    public string Subject(string clientId, long userId) => Base64Url.EncodeToString(
        HMACSHA256.HashData(_subjectKey, Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{clientId}:{userId}"))));

    public void Dispose() => _ecdsa.Dispose();

    /// <summary>Identity:OAuthKeyFile, else the file in systemd's state folder (the server on a release that setup.sh did not see).</summary>
    private static string? KeyFile(IdentityOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.OAuthKeyFile)) return options.OAuthKeyFile;
        var state = Environment.GetEnvironmentVariable("STATE_DIRECTORY")?.Split(':')[0];
        return string.IsNullOrEmpty(state) ? null : Path.Combine(state, "oauth-signing-key");
    }

    /// <summary>The key kept in the file, or a new one written there once, readable only by this user.</summary>
    private static string ReadOrMake(string file, ILogger logger)
    {
        if (File.Exists(file)) return File.ReadAllText(file).Trim();
        using var made = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var text = Convert.ToBase64String(made.ExportPkcs8PrivateKey());
        var create = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) create.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            using (var writer = new StreamWriter(file, Encoding.ASCII, create)) writer.Write(text);
        }
        catch (IOException) when (File.Exists(file))
        {
            // Another start wrote it first: use that one.
            return File.ReadAllText(file).Trim();
        }

        LogKeyMade(logger, file);
        return text;
    }

    [LoggerMessage(LogLevel.Warning,
        "Made the Login with Dalan key in {File}. Keep this file (and back it up): the sites' user ids come from it.")]
    private static partial void LogKeyMade(ILogger logger, string file);

    [LoggerMessage(LogLevel.Warning,
        "Identity:OAuthSigningKey is not set. Using a temporary key: the sites' user ids and keys change when the server restarts.")]
    private static partial void LogTemporaryKey(ILogger logger);
}
