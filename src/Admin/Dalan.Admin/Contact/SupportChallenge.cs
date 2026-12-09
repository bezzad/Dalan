using System.Net;
using System.Security.Cryptography;
using System.Text;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Contact;

public sealed class SupportChallenge
{
    public Guid Id { get; set; }
    public required IPAddress Address { get; set; }
    public required string ProtectedAnswer { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}

internal sealed class SupportChallenges(
    IDbContextFactory<AdminDb> dbFactory, IOptionsMonitor<AdminOptions> options, TimeProvider time, IDataProtectionProvider protection)
{
    private readonly IDataProtector _answers = protection.CreateProtector("Dalan.Support.Challenge");

    public async Task<IResult> IssueAsync(HttpContext http)
    {
        var address = AddressOf(http);
        if (address is null) return AdminJson.BadRequest("The address of the connection is unknown.");
        http.Response.Headers.CacheControl = "no-store";
        var cancellation = http.RequestAborted;
        var now = time.GetUtcNow();
        var limits = options.CurrentValue;
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        await LockAsync(db, $"support-challenge:{address}", cancellation);
        var dayAgo = now.AddDays(-1);
        if (await db.SupportChallenges.CountAsync(c => c.Address == address && c.CreatedAt > dayAgo, cancellation)
            >= limits.SupportChallengePerAddressPerDay)
            return AdminJson.Error(429, "challenge_limit", "Too many new challenges. Try again later.");

        var digits = new char[limits.SupportChallengeDigits];
        for (var index = 0; index < digits.Length; index++) digits[index] = (char)('0' + RandomNumberGenerator.GetInt32(10));
        var challenge = new SupportChallenge
        {
            Id = Guid.NewGuid(), Address = address, ProtectedAnswer = _answers.Protect(new string(digits)),
            CreatedAt = now, ExpiresAt = now.AddMinutes(limits.SupportChallengeMinutes),
        };
        db.Add(challenge);
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return AdminJson.Ok(new { challenge.Id, ImageUrl = $"/api/support/challenge/{challenge.Id:D}/image",
            AudioUrl = $"/api/support/challenge/{challenge.Id:D}/audio" });
    }

    public async Task<IResult> MediaAsync(Guid id, bool audio, HttpContext http)
    {
        http.Response.Headers.CacheControl = "no-store";
        var address = AddressOf(http);
        if (address is null) return Results.NotFound();
        var now = time.GetUtcNow();
        var attempts = options.CurrentValue.SupportChallengeAttempts;
        await using var db = await dbFactory.CreateDbContextAsync(http.RequestAborted);
        var answer = await db.SupportChallenges.Where(c => c.Id == id && c.Address == address && c.ExpiresAt > now
            && c.UsedAt == null && c.Attempts < attempts)
            .Select(c => c.ProtectedAnswer).FirstOrDefaultAsync(http.RequestAborted);
        if (Unprotect(answer) is not { } digits) return Results.NotFound();
        return audio
            ? Results.Bytes(SupportChallengeMedia.Audio(digits), "audio/wav")
            : Results.Bytes(SupportChallengeMedia.Image(digits), "image/bmp");
    }

    public async Task<bool> SpendAsync(Guid? id, string? answer, IPAddress address, CancellationToken cancellation)
    {
        if (id is null || string.IsNullOrWhiteSpace(answer) || answer.Length > 16) return false;
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var challenge = await db.SupportChallenges
            .FromSql($"SELECT * FROM admin.support_challenges WHERE id = {id.Value} FOR UPDATE")
            .SingleOrDefaultAsync(cancellation);
        if (challenge is null || !challenge.Address.Equals(address) || challenge.ExpiresAt <= now
            || challenge.UsedAt != null || challenge.Attempts >= options.CurrentValue.SupportChallengeAttempts)
            return false;

        var provided = string.Concat(answer.Trim().Select(digit =>
            digit is >= '۰' and <= '۹' ? (char)('0' + digit - '۰')
            : digit is >= '٠' and <= '٩' ? (char)('0' + digit - '٠') : digit));
        var passed = Unprotect(challenge.ProtectedAnswer) is { } expected &&
            CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.ASCII.GetBytes(expected));
        challenge.Attempts++;
        if (passed) challenge.UsedAt = now;
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return passed;
    }

    private string? Unprotect(string? answer)
    {
        if (answer is null) return null;
        try { return _answers.Unprotect(answer); }
        catch (CryptographicException) { return null; }
    }

    internal static IPAddress? AddressOf(HttpContext http) => http.Connection.RemoteIpAddress is { IsIPv4MappedToIPv6: true } mapped
        ? mapped.MapToIPv4() : http.Connection.RemoteIpAddress;

    internal static Task<int> LockAsync(AdminDb db, string key, CancellationToken cancellation) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellation);
}
