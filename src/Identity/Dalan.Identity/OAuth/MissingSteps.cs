using Dalan.Identity.Sessions;
using Dalan.Identity.Users;

namespace Dalan.Identity.OAuth;

/// <summary>
/// AUTH-60: the one step a person must do next for a client: what (one of <see cref="Choices"/>, each a step kind) and why
/// (<c>account</c>: AUTH-57, <c>method</c>: AUTH-58). No choice left means the server cannot do any of them (AUTH-67).
/// </summary>
internal sealed record MissingStep(string Reason, string[] Choices)
{
    /// <summary>The key of the loop guard (AUTH-69): the same step asked again is a failed round.</summary>
    public string Key => $"{Reason}:{string.Join(',', Choices)}";
}

/// <summary>
/// AUTH-60: only the missing part is asked, account first, then the method. A step's code goes to the account's own contact
/// (<c>prove_*</c>) or proves a new one for this account (<c>add_*</c>); both add a proof to this session.
/// </summary>
internal static class MissingSteps
{
    public const string AddEmail = "add_email";
    public const string AddPhone = "add_phone";
    public const string ProveEmail = "prove_email";
    public const string ProvePhone = "prove_phone";

    /// <summary>Null: both policies are met with these proofs at <paramref name="now"/>.</summary>
    public static MissingStep? Next(
        AccountPolicy account, MethodPolicy method, User user, IReadOnlyCollection<SessionProof> proofs, DateTimeOffset now,
        int maxAuthAgeSeconds, bool smsOn, bool emailOn)
    {
        var email = EmailStep(user);
        var phone = PhoneStep(user);
        string[] Usable(params string[] steps) =>
            [.. steps.Where(step => step is AddEmail or ProveEmail ? emailOn : smsOn)];

        var mail = AccountPolicies.EmailOf(user) == ContactState.Verified;
        var tel = AccountPolicies.PhoneOf(user) == ContactState.Verified;
        if (!AccountPolicies.IsMet(account, mail ? ContactState.Verified : ContactState.None, tel ? ContactState.Verified : ContactState.None))
        {
            return new MissingStep("account", account switch
            {
                AccountPolicy.VerifiedEmail => Usable(email),
                AccountPolicy.VerifiedPhone => Usable(phone),
                AccountPolicy.VerifiedEmailOrPhone => Usable(email, phone),
                _ => Usable(mail ? phone : email),
            });
        }

        var since = now.AddSeconds(-maxAuthAgeSeconds);
        var freshEmail = mail && proofs.Any(proof => proof.Method == SessionTokens.ByEmail && proof.At >= since);
        var freshPhone = tel && proofs.Any(proof => proof.Method == SessionTokens.BySms && proof.At >= since);
        if (MethodPolicies.IsMet(method, freshEmail, freshPhone)) return null;
        return new MissingStep("method", method switch
        {
            MethodPolicy.EmailAuthentication => Usable(email),
            MethodPolicy.PhoneAuthentication => Usable(phone),
            MethodPolicy.EmailOrPhoneAuthentication => Usable(email, phone),
            _ => Usable(freshEmail ? phone : email),
        });
    }

    /// <summary>A code to the account's own email (proven or not), or a new email for it.</summary>
    private static string EmailStep(User user) => user.Email is not null ? ProveEmail : AddEmail;

    private static string PhoneStep(User user) => user.Phone is not null ? ProvePhone : AddPhone;
}
