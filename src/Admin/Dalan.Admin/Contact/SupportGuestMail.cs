using Dalan.Admin.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dalan.Admin.Contact;

internal sealed partial class SupportGuestMail(
    IDbContextFactory<AdminDb> dbFactory, SupportGuestAccess access, SupportDispatch dispatch, IOptionsMonitor<AdminOptions> options,
    TimeProvider time, ILogger<SupportGuestMail> logger) : BackgroundService
{
    private volatile TaskCompletionSource _wake = NewSignal();

    public void Wake() => _wake.TrySetResult();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _wake.Task.WaitAsync(TimeSpan.FromSeconds(options.CurrentValue.SupportMailRetrySeconds), time, stoppingToken);
            }
            catch (TimeoutException) { }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }

            _wake = NewSignal();
            try
            {
                await using var db = await dbFactory.CreateDbContextAsync(stoppingToken);
                var now = time.GetUtcNow();
                var old = now.AddDays(-options.CurrentValue.SupportPendingDays);
                await db.SupportChallenges.Where(c => c.CreatedAt < now.AddDays(-1)).ExecuteDeleteAsync(stoppingToken);
                await db.ContactMessages.Where(m => m.AwaitingGuestProof && m.At < old).ExecuteDeleteAsync(stoppingToken);
                await db.SupportGuestLinks.Where(l => l.CreatedAt < old).ExecuteDeleteAsync(stoppingToken);
                var jobs = await db.SupportGuestLinks.AsNoTracking()
                    .Where(l => l.ProtectedToken != null && l.ExpiresAt > now && l.NextAttemptAt <= now)
                    .OrderBy(l => l.Id).Take(options.CurrentValue.PageSize).Select(l => l.Id).ToListAsync(stoppingToken);
                foreach (var id in jobs) await access.DeliverAsync(id, stoppingToken);
                var events = await db.SupportJobs.AsNoTracking().Where(j => j.NextAttemptAt <= now)
                    .OrderBy(j => j.NextAttemptAt).ThenBy(j => j.Id).Take(options.CurrentValue.PageSize)
                    .Select(j => j.Id).ToListAsync(stoppingToken);
                foreach (var id in events) await dispatch.TryAsync(id, stoppingToken);
            }
#pragma warning disable CA1031 // An unavailable database or mail server must not stop retrying pending work.
            catch (Exception exception) when (exception is not OperationCanceledException)
#pragma warning restore CA1031
            {
                LogWorkerFailed(exception.GetType().Name);
            }
        }
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    [LoggerMessage(LogLevel.Warning, "Support mail delivery will retry ({Error}).")]
    private partial void LogWorkerFailed(string error);
}
