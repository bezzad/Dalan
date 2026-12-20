using Dalan.Identity.Users;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-57: what a client asks of the account, kept on the client row. The wire and database names are in <see cref="AccountPolicies"/>.</summary>
public enum AccountPolicy
{
    AnyDalanAccount,
    VerifiedEmail,
    VerifiedPhone,
    VerifiedEmailOrPhone,
    VerifiedEmailAndPhone,
}

/// <summary>AUTH-57: the state of one contact of an account.</summary>
public enum ContactState
{
    None,
    Unverified,
    Verified,
}

/// <summary>
/// AUTH-57: the one place that says whether an account meets a client's account policy. Authorize and token (and refresh,
/// once it exists) ask here; nothing in the request is read, so a request can never weaken the policy.
/// </summary>
public static class AccountPolicies
{
    /// <summary>The safe default, and what every client made before AUTH-57 has (its behavior before the rule).</summary>
    public const AccountPolicy Default = AccountPolicy.AnyDalanAccount;

    private static readonly (AccountPolicy Policy, string Name)[] Names =
    [
        (AccountPolicy.AnyDalanAccount, "ANY_DALAN_ACCOUNT"),
        (AccountPolicy.VerifiedEmail, "VERIFIED_EMAIL"),
        (AccountPolicy.VerifiedPhone, "VERIFIED_PHONE"),
        (AccountPolicy.VerifiedEmailOrPhone, "VERIFIED_EMAIL_OR_PHONE"),
        (AccountPolicy.VerifiedEmailAndPhone, "VERIFIED_EMAIL_AND_PHONE"),
    ];

    /// <summary>The five names, as the API and the database's check constraint write them.</summary>
    public static IEnumerable<string> AllNames => Names.Select(pair => pair.Name);

    public static string Name(AccountPolicy policy) => Names.First(pair => pair.Policy == policy).Name;

    /// <summary>The policy of an exact name (case and spaces count); null for anything else, never a guess.</summary>
    public static AccountPolicy? Parse(string? name)
    {
        foreach (var (policy, known) in Names)
            if (string.Equals(name, known, StringComparison.Ordinal)) return policy;
        return null;
    }

    /// <summary>AUTH-48: verified only with Dalan's own proof; a contact only in the unverified field is unverified.</summary>
    public static ContactState EmailOf(User user) =>
        user.Email is not null && user.EmailVerifiedAt is not null ? ContactState.Verified
        : user.Email is not null || user.UnverifiedEmail is not null ? ContactState.Unverified
        : ContactState.None;

    public static ContactState PhoneOf(User user) =>
        user.Phone is not null && user.PhoneVerifiedAt is not null ? ContactState.Verified
        : user.Phone is not null || user.UnverifiedPhone is not null ? ContactState.Unverified
        : ContactState.None;

    /// <summary>The truth table of AUTH-57: only a verified contact counts.</summary>
    public static bool IsMet(AccountPolicy policy, ContactState email, ContactState phone)
    {
        var mail = email == ContactState.Verified;
        var tel = phone == ContactState.Verified;
        return policy switch
        {
            AccountPolicy.AnyDalanAccount => true,
            AccountPolicy.VerifiedEmail => mail,
            AccountPolicy.VerifiedPhone => tel,
            AccountPolicy.VerifiedEmailOrPhone => mail || tel,
            AccountPolicy.VerifiedEmailAndPhone => mail && tel,
            _ => false,
        };
    }

    public static bool IsMet(AccountPolicy policy, User user) => IsMet(policy, EmailOf(user), PhoneOf(user));

    /// <summary>
    /// AUTH-75: the weakest policy that is met exactly when both are: the client's own and the one the app asked for. A request
    /// can only add to the client's policy, never take from it.
    /// </summary>
    public static AccountPolicy Combine(AccountPolicy saved, AccountPolicy asked)
    {
        ContactState[] states = [ContactState.None, ContactState.Unverified, ContactState.Verified];
        var pairs = (from e in states from p in states select (e, p)).ToArray();
        foreach (var candidate in Names.Select(pair => pair.Policy))
            if (pairs.All(pair => IsMet(candidate, pair.e, pair.p) == (IsMet(saved, pair.e, pair.p) && IsMet(asked, pair.e, pair.p))))
                return candidate;
        return AccountPolicy.VerifiedEmailAndPhone;
    }

    /// <summary>AUTH-75: the client's policy with what the app asked for at authorize (null: nothing more).</summary>
    public static AccountPolicy? Effective(string savedName, string? askedName) =>
        Parse(savedName) is not { } saved ? null
        : askedName is null ? saved
        : Parse(askedName) is { } asked ? Combine(saved, asked) : null;

    /// <summary>The error code the authorize page shows when the account misses the policy.</summary>
    public static string Missing(AccountPolicy policy) => Name(policy).ToLowerInvariant() + "_required";
}
