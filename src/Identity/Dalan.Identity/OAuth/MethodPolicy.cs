using Dalan.Identity.Sessions;

namespace Dalan.Identity.OAuth;

/// <summary>AUTH-58: what a client asks of the login itself, apart from the account (AUTH-57). Wire names in <see cref="MethodPolicies"/>.</summary>
public enum MethodPolicy
{
    AnySupportedMethod,
    EmailAuthentication,
    PhoneAuthentication,
    EmailOrPhoneAuthentication,
    BothEmailAndPhoneAuthentication,
}

/// <summary>
/// AUTH-58, AUTH-59, AUTH-67, AUTH-68: the one place that says whether the proofs of a session meet a client's method policy,
/// which policy is stronger, and how it is written as an <c>acr</c> value. Only Dalan's own proofs count: an email code
/// (email) and an SMS code (sms). A password, GitHub, Google, a passkey or a trusted device never prove an email or a phone.
/// </summary>
public static class MethodPolicies
{
    /// <summary>The safe default, and what every client made before AUTH-58 has (its behavior before the rule).</summary>
    public const MethodPolicy Default = MethodPolicy.AnySupportedMethod;

    private static readonly (MethodPolicy Policy, string Name)[] Names =
    [
        (MethodPolicy.AnySupportedMethod, "ANY_SUPPORTED_METHOD"),
        (MethodPolicy.EmailAuthentication, "EMAIL_AUTHENTICATION"),
        (MethodPolicy.PhoneAuthentication, "PHONE_AUTHENTICATION"),
        (MethodPolicy.EmailOrPhoneAuthentication, "EMAIL_OR_PHONE_AUTHENTICATION"),
        (MethodPolicy.BothEmailAndPhoneAuthentication, "BOTH_EMAIL_AND_PHONE_AUTHENTICATION"),
    ];

    public static IEnumerable<string> AllNames => Names.Select(pair => pair.Name);

    public static string Name(MethodPolicy policy) => Names.First(pair => pair.Policy == policy).Name;

    /// <summary>The policy of an exact name (case and spaces count); null for anything else, never a guess.</summary>
    public static MethodPolicy? Parse(string? name)
    {
        foreach (var (policy, known) in Names)
            if (string.Equals(name, known, StringComparison.Ordinal)) return policy;
        return null;
    }

    /// <summary>AUTH-68: the <c>acr</c> value of a policy: the issuer, "/acr/", the name in lower case with dashes.</summary>
    public static string Acr(string issuer, MethodPolicy policy) => $"{issuer}/acr/{Name(policy).ToLowerInvariant().Replace('_', '-')}";

    /// <summary>AUTH-59: the policy of an <c>acr</c> value of this issuer; null for any other value.</summary>
    public static MethodPolicy? FromAcr(string issuer, string? value)
    {
        foreach (var (policy, _) in Names)
            if (string.Equals(value, Acr(issuer, policy), StringComparison.Ordinal)) return policy;
        return null;
    }

    /// <summary>
    /// AUTH-59: the policy that meets both. The two only add up, so a request can make it stronger, never weaker: any and X is
    /// X; email or phone and email is email; email and phone is both.
    /// </summary>
    public static MethodPolicy Stronger(MethodPolicy a, MethodPolicy b)
    {
        if (a == b || b == MethodPolicy.AnySupportedMethod) return a;
        if (a == MethodPolicy.AnySupportedMethod) return b;
        if (a == MethodPolicy.BothEmailAndPhoneAuthentication || b == MethodPolicy.BothEmailAndPhoneAuthentication)
            return MethodPolicy.BothEmailAndPhoneAuthentication;
        if (a == MethodPolicy.EmailOrPhoneAuthentication) return b;
        if (b == MethodPolicy.EmailOrPhoneAuthentication) return a;
        return MethodPolicy.BothEmailAndPhoneAuthentication;
    }

    /// <summary>Whether <paramref name="given"/> is at least as strong as <paramref name="needed"/>.</summary>
    public static bool Covers(MethodPolicy given, MethodPolicy needed) => Stronger(given, needed) == given;

    /// <summary>AUTH-58: met with a fresh email proof and a fresh phone proof (each to the account's verified contact).</summary>
    public static bool IsMet(MethodPolicy policy, bool email, bool phone) => policy switch
    {
        MethodPolicy.AnySupportedMethod => true,
        MethodPolicy.EmailAuthentication => email,
        MethodPolicy.PhoneAuthentication => phone,
        MethodPolicy.EmailOrPhoneAuthentication => email || phone,
        MethodPolicy.BothEmailAndPhoneAuthentication => email && phone,
        _ => false,
    };

    /// <summary>
    /// AUTH-67: a policy is possible only when this server can send what it needs: email codes for email, SMS for the phone.
    /// Any other pair with the account policy is valid: the two add up.
    /// </summary>
    public static bool IsPossible(MethodPolicy policy, bool smsOn, bool emailOn) => policy switch
    {
        MethodPolicy.AnySupportedMethod => true,
        MethodPolicy.EmailAuthentication => emailOn,
        MethodPolicy.PhoneAuthentication => smsOn,
        MethodPolicy.EmailOrPhoneAuthentication => smsOn || emailOn,
        MethodPolicy.BothEmailAndPhoneAuthentication => smsOn && emailOn,
        _ => false,
    };
}

/// <summary>
/// AUTH-68: <c>amr</c> and <c>auth_time</c> from the proofs this session really has (the session proof log). Nothing is
/// guessed: RFC 8176 <c>pwd</c>, <c>sms</c>, <c>otp</c>, <c>mfa</c>; Dalan's own <c>email</c>, <c>github</c>, <c>google</c>,
/// <c>totp</c>. The development login proves nothing and gives no value.
/// </summary>
public static class AuthenticationMethods
{
    public const string Otp = SessionTokens.ByRecoveryCode;
    public const string Mfa = "mfa";

    /// <summary>Every value <c>amr</c> may have, in its order; listed in discovery and the docs.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        SessionTokens.ByPassword, SessionTokens.BySms, SessionTokens.ByEmail, SessionTokens.ByGitHub, SessionTokens.ByGoogle, Otp,
        SessionTokens.ByTotp, Mfa,
    ];

    /// <summary>
    /// The <c>amr</c> of these proofs. A TOTP code is also RFC 8176 <c>otp</c>; a recovery code is only <c>otp</c>. <c>mfa</c>
    /// only for two kinds of factor really proven: a second-factor code with another proof, or a password with an SMS or email code. A trusted device skips the TOTP code, so
    /// it gives no <c>totp</c> and no <c>mfa</c>.
    /// </summary>
    public static string[] Amr(IEnumerable<SessionProof> proofs)
    {
        var have = proofs.Select(proof => proof.Method).ToHashSet(StringComparer.Ordinal);
        var second = have.Contains(SessionTokens.ByTotp) || have.Contains(SessionTokens.ByRecoveryCode);
        var code = have.Contains(SessionTokens.BySms) || have.Contains(SessionTokens.ByEmail);
        var mfa = (second && have.Count > 1) || (have.Contains(SessionTokens.ByPassword) && code);
        return
        [
            .. All.Where(value => value switch
            {
                Otp => second,
                Mfa => mfa,
                _ => have.Contains(value),
            }),
        ];
    }

    /// <summary>The newest proof of the session: when the person last proved who they are. Null with no proof.</summary>
    public static DateTimeOffset? AuthTime(IEnumerable<SessionProof> proofs) =>
        proofs.Select(proof => (DateTimeOffset?)proof.At).Max();
}
