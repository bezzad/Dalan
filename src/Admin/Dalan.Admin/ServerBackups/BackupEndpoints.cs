using System.Globalization;
using System.Text.RegularExpressions;
using Dalan.Admin.AdminApi;
using Dalan.Admin.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.ServerBackups;

internal sealed record BackupJson(string Name, long Size, DateTimeOffset At, bool Uploaded);

/// <summary>ADM-29: keep the newest <c>Value</c> backups ("count") or those of the last <c>Value</c> days ("days").</summary>
internal sealed record RetentionJson(string Keep, int Value);

internal sealed record BackupsResponse(
    IEnumerable<BackupJson> Backups, bool BackupWaiting, bool RestoreWaiting, string? BackupStatus, string? RestoreStatus,
    IEnumerable<string> Deleting, RetentionJson? Retention);

internal sealed record RestoreRequest(string? Confirm);

internal sealed record RetentionRequest(string? Keep, int? Value);

/// <summary>
/// ADM-21, ADM-22, ADM-28, ADM-29: the backups of the server. This process only reads the archives and writes request files;
/// root does the rest (deploy/backup.sh, restore.sh, prune.sh, started by dalan-backup.path, dalan-restore.path and
/// dalan-prune.path, OPS-20, OPS-25).
/// </summary>
internal static partial class BackupEndpoints
{
    /// <summary>The word the admin types before a restore.</summary>
    public const string Confirm = "RESTORE";

    /// <summary>The names backup.sh and the upload give; restore.sh takes only these (no "/", no "..").</summary>
    [GeneratedRegex(@"^dalan-[A-Za-z0-9-]+\.tar\.gz$")]
    private static partial Regex ArchiveName();

    /// <summary>ADM-29: the largest count or number of days; prune.sh takes at most four digits.</summary>
    public const int MaxRetention = 9999;

    /// <summary>The one line of requests/retention; prune.sh reads the same.</summary>
    [GeneratedRegex(@"^(count|days) ([1-9][0-9]{0,3})$")]
    private static partial Regex RetentionLine();

    public static void MapBackups(this RouteGroupBuilder admin)
    {
        admin.MapGet("/backups", List);
        admin.MapPost("/backups", StartAsync);
        admin.MapPost("/backups/upload", UploadAsync);
        admin.MapGet("/backups/{name}", DownloadAsync);
        admin.MapPost("/backups/{name}/restore", RestoreAsync);
        admin.MapDelete("/backups/{name}", DeleteAsync);
        admin.MapPut("/backups/retention", RetentionAsync);
    }

    private static string Folder(IHostEnvironment environment, IOptionsMonitor<AdminOptions> options) =>
        Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.CurrentValue.BackupFolder));

    private static IEnumerable<BackupJson> Archives(string folder, bool uploaded) =>
        Directory.Exists(folder)
            ? new DirectoryInfo(folder).EnumerateFiles("dalan-*.tar.gz")
                .Where(f => ArchiveName().IsMatch(f.Name) && f.LinkTarget is null)
                .Select(f => new BackupJson(f.Name, f.Length, new DateTimeOffset(f.LastWriteTimeUtc, TimeSpan.Zero), uploaded))
            : [];

    /// <summary>The archive with this name, from the folder or its uploads; null for any other name.</summary>
    private static string? Find(string folder, string name)
    {
        if (!ArchiveName().IsMatch(name)) return null;
        return new[] { Path.Combine(folder, name), Path.Combine(folder, "uploads", name) }.FirstOrDefault(File.Exists);
    }

    private static string? Status(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : null;

    private static IResult List(IHostEnvironment environment, IOptionsMonitor<AdminOptions> options)
    {
        var folder = Folder(environment, options);
        var requests = Path.Combine(folder, "requests");
        return AdminJson.Ok(new BackupsResponse(
            [.. Archives(folder, false).Concat(Archives(Path.Combine(folder, "uploads"), true)).OrderByDescending(b => b.At)],
            File.Exists(Path.Combine(requests, "backup")), File.Exists(Path.Combine(requests, "restore")),
            Status(Path.Combine(folder, "backup-status")), Status(Path.Combine(folder, "restore-status")),
            Deleting(requests), Retention(Path.Combine(requests, "retention"))));
    }

    /// <summary>ADM-28: the archives that wait for prune.sh to delete them.</summary>
    private static string[] Deleting(string requests) =>
        Directory.Exists(requests)
            ? [.. new DirectoryInfo(requests).EnumerateFiles("delete-*").Select(f => f.Name["delete-".Length..])
                .Where(n => ArchiveName().IsMatch(n)).Order(StringComparer.Ordinal)]
            : [];

    /// <summary>ADM-29: the admin's choice, or null when there is none (prune.sh then keeps BACKUP_KEEP_DAYS).</summary>
    private static RetentionJson? Retention(string path)
    {
        var match = Status(path) is { } line ? RetentionLine().Match(line) : null;
        return match is { Success: true }
            ? new RetentionJson(match.Groups[1].Value, int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture))
            : null;
    }

    /// <summary>
    /// ADM-21: writes a request file for root's scripts. False when the server cannot write there: setup.sh did not make the
    /// folder, or the running dalan.service is older than the one that may write it (ProtectSystem=strict).
    /// </summary>
    private static async Task<bool> WriteRequestAsync(string folder, string file, string text, ILoggerFactory loggers, CancellationToken cancel)
    {
        try
        {
            var requests = Directory.CreateDirectory(Path.Combine(folder, "requests")).FullName;
            await File.WriteAllTextAsync(Path.Combine(requests, file), text, cancel);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            NotWritable(loggers, folder, e);
            return false;
        }
    }

    private static void NotWritable(ILoggerFactory loggers, string folder, Exception e) =>
        LogNotWritable(loggers.CreateLogger("Dalan.Admin.Backups"), e, folder);

    [LoggerMessage(LogLevel.Error, "The server cannot write to the backup folder {Folder}. Run deploy/install.sh once more (docs/SERVER.md section 4).")]
    private static partial void LogNotWritable(ILogger logger, Exception exception, string folder);

    private static async Task<IResult> StartAsync(
        HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit, ILoggerFactory loggers)
    {
        var folder = Folder(environment, options);
        if (!await WriteRequestAsync(folder, "backup", "", loggers, http.RequestAborted)) return NotReady(folder);
        await audit.RecordAsync(AdminFilter.UserId(http), "backup.start", "backup", null, http.RequestAborted);
        return Results.StatusCode(StatusCodes.Status202Accepted);
    }

    private static async Task<IResult> DownloadAsync(
        string name, HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit)
    {
        if (Find(Folder(environment, options), name) is not { } path) return NotFound();
        await audit.RecordAsync(AdminFilter.UserId(http), "backup.download", name, null, http.RequestAborted);
        return Results.File(path, "application/gzip", name, enableRangeProcessing: true);
    }

    /// <summary>ADM-22: the raw body is the archive; it is kept only when it is gzip and not bigger than the limit.</summary>
    private static async Task<IResult> UploadAsync(
        HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit, TimeProvider time,
        ILoggerFactory loggers)
    {
        var max = options.CurrentValue.BackupMaxUploadMb * 1024L * 1024L;
        if (http.Request.ContentLength > max) return TooLarge(options);
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = max + 1;

        var folder = Folder(environment, options);
        string uploads, part;
        FileStream file;
        try
        {
            uploads = Directory.CreateDirectory(Path.Combine(folder, "uploads")).FullName;
            part = Path.Combine(uploads, $".upload-{Guid.NewGuid():N}.part");
            file = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            NotWritable(loggers, folder, e);
            return NotReady(folder);
        }
        long size = 0;
        var gzip = false;
        try
        {
            await using (file)
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await http.Request.Body.ReadAsync(buffer, http.RequestAborted)) > 0)
                {
                    if (size == 0) gzip = read >= 2 && buffer[0] == 0x1f && buffer[1] == 0x8b;
                    if (!gzip) break;
                    size += read;
                    if (size > max) break;
                    await file.WriteAsync(buffer.AsMemory(0, read), http.RequestAborted);
                }
            }
            if (!gzip) return AdminJson.BadRequest("Send a backup archive (.tar.gz) as the body.");
            if (size > max) return TooLarge(options);

            var name = "dalan-upload-" + time.GetUtcNow().ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + ".tar.gz";
            var path = Path.Combine(uploads, name);
            File.Move(part, path, overwrite: true);
            await audit.RecordAsync(AdminFilter.UserId(http), "backup.upload", name,
                size.ToString(CultureInfo.InvariantCulture) + " bytes", http.RequestAborted);
            return Results.Json(new BackupJson(name, size, time.GetUtcNow(), true), AdminJson.Options,
                statusCode: StatusCodes.Status201Created);
        }
        finally
        {
            File.Delete(part);
        }
    }

    private static async Task<IResult> RestoreAsync(
        string name, HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit,
        ILoggerFactory loggers)
    {
        var folder = Folder(environment, options);
        if (Find(folder, name) is null) return NotFound();
        if (await AdminJson.ReadAsync<RestoreRequest>(http) is not { Confirm: Confirm })
            return AdminJson.Error(StatusCodes.Status400BadRequest, "confirm_needed",
                $$"""A restore replaces the whole server. Send JSON like {"confirm": "{{Confirm}}"}.""");

        if (!await WriteRequestAsync(folder, "restore", name + "\n", loggers, http.RequestAborted)) return NotReady(folder);
        await audit.RecordAsync(AdminFilter.UserId(http), "backup.restore", name, null, http.RequestAborted);
        return Results.StatusCode(StatusCodes.Status202Accepted);
    }

    /// <summary>ADM-28: root's prune.sh deletes it (the folder is root's); the page shows it as deleting until then.</summary>
    private static async Task<IResult> DeleteAsync(
        string name, HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit,
        ILoggerFactory loggers)
    {
        var folder = Folder(environment, options);
        if (Find(folder, name) is null) return NotFound();
        if (!await WriteRequestAsync(folder, "delete-" + name, "", loggers, http.RequestAborted)) return NotReady(folder);
        await audit.RecordAsync(AdminFilter.UserId(http), "backup.delete", name, null, http.RequestAborted);
        return Results.StatusCode(StatusCodes.Status202Accepted);
    }

    /// <summary>ADM-29: dalan-prune.path sees the change and prune.sh applies it at once, and again after each backup.</summary>
    private static async Task<IResult> RetentionAsync(
        HttpContext http, IHostEnvironment environment, IOptionsMonitor<AdminOptions> options, IAuditLog audit, ILoggerFactory loggers)
    {
        if (await AdminJson.ReadAsync<RetentionRequest>(http) is not { Keep: "count" or "days", Value: >= 1 and <= MaxRetention } choice)
            return AdminJson.Error(StatusCodes.Status400BadRequest, "bad_retention",
                $$"""Send JSON like {"keep": "count", "value": 5}: keep is count or days, value is 1 to {{MaxRetention}}.""");

        var folder = Folder(environment, options);
        var line = string.Create(CultureInfo.InvariantCulture, $"{choice.Keep} {choice.Value}");
        if (!await WriteRequestAsync(folder, "retention", line + "\n", loggers, http.RequestAborted)) return NotReady(folder);
        await audit.RecordAsync(AdminFilter.UserId(http), "backup.retention", "backup", line, http.RequestAborted);
        return Results.NoContent();
    }

    /// <summary>ADM-21 (m69): a clear answer instead of a 500 the page could only call "check your connection".</summary>
    private static IResult NotReady(string folder) => AdminJson.Error(StatusCodes.Status503ServiceUnavailable, "backup_not_ready",
        $"The server cannot write to {folder}. Run deploy/install.sh once more: it makes the backup folders and installs " +
        "the dalan.service that may write them, then restarts the server (docs/SERVER.md section 4).");

    private static IResult NotFound() => AdminJson.NotFound("backup_not_found", "There is no backup with this name.");

    private static IResult TooLarge(IOptionsMonitor<AdminOptions> options) => AdminJson.Error(StatusCodes.Status413PayloadTooLarge,
        "too_large", $"A backup may be at most {options.CurrentValue.BackupMaxUploadMb} MB (Admin:BackupMaxUploadMb).");
}
