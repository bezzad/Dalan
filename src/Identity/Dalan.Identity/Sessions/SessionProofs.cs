using Dalan.Identity.Data;
using Microsoft.EntityFrameworkCore;

namespace Dalan.Identity.Sessions;

/// <summary>AUTH-68: one proof a session really has: how (<c>sms</c>, <c>email</c>, <c>pwd</c>, <c>totp</c>, ...) and when.</summary>
public sealed record SessionProof(string Method, DateTimeOffset At);

/// <summary>A row of <c>identity.session_proofs</c>, as raw SQL reads it.</summary>
internal sealed record SessionProofRow(string Method, DateTimeOffset ProvedAt);

/// <summary>
/// AUTH-68: the proof log of the sessions (<c>identity.session_proofs</c>). The only source of <c>amr</c>, <c>auth_time</c>
/// and fresh proofs (AUTH-58); a row goes with its session. Only raw SQL reads it.
/// </summary>
internal static class SessionProofs
{
    public static async Task AddAsync(IdentityDb db, long sessionId, IEnumerable<SessionProof> proofs, CancellationToken cancellationToken)
    {
        foreach (var proof in proofs)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO identity.session_proofs (session_id, method, proved_at) VALUES ({sessionId}, {proof.Method}, {proof.At})
                """, cancellationToken);
        }
    }

    public static async Task<List<SessionProof>> OfAsync(IdentityDb db, long sessionId, CancellationToken cancellationToken) =>
        [
            .. (await db.Database.SqlQuery<SessionProofRow>($"""
                SELECT method, proved_at FROM identity.session_proofs WHERE session_id = {sessionId} ORDER BY proved_at, id
                """).ToListAsync(cancellationToken)).Select(row => new SessionProof(row.Method, row.ProvedAt)),
        ];
}
