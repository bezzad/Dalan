using Dalan.Identity.Contracts;

namespace Dalan.Identity.Users;

public sealed class User
{
    public long Id { get; private set; }
    /// <summary>Null for a user who logged in only by email (level 1). A user with a phone is level 2 (AUTH-19, AUTH-26).</summary>
    public string? Phone { get; set; }

    /// <summary>In lower case. Null for a user who logged in only by SMS (AUTH-24).</summary>
    public string? Email { get; set; }

    /// <summary>The id of the user's GitHub account, set by the first GitHub login (AUTH-28).</summary>
    public long? GithubId { get; set; }

    /// <summary>AUTH-54: the "sub" of the user's Google account, set by the first Google login.</summary>
    public string? GoogleSub { get; set; }

    public required string DisplayName { get; set; }
    public string? Username { get; set; }

    /// <summary>Argon2id in PHC text form, or null when the user never set a password (AUTH-13).</summary>
    public string? PasswordHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>AUTH-19.</summary>
    public BuilderState Builder { get; set; }

    public DateTimeOffset? BuilderRequestedAt { get; set; }

    /// <summary>AUTH-48: when <see cref="Phone"/> was proven (an SMS code). Set whenever Phone is.</summary>
    public DateTimeOffset? PhoneVerifiedAt { get; set; }

    /// <summary>AUTH-48: when <see cref="Email"/> was proven (an email code, a link or GitHub). Set whenever Email is.</summary>
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    /// <summary>AUTH-48: a number written but not proven yet. Not unique, never a way to log in, never sent to.</summary>
    public string? UnverifiedPhone { get; set; }

    /// <summary>AUTH-48, AUTH-49: an address written but not proven yet; only the proof link goes to it.</summary>
    public string? UnverifiedEmail { get; set; }

    /// <summary>AUTH-47.</summary>
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    /// <summary>AUTH-47: ten ASCII digits with a right check digit.</summary>
    public string? NationalId { get; set; }

    /// <summary>AUTH-50: the last answer of the national id check ("match", "no_match", "unknown") for this phone and id.</summary>
    public string? NationalIdCheck { get; set; }

    public DateTimeOffset? NationalIdCheckedAt { get; set; }

    /// <summary>AUTH-20: set while an admin has suspended the user.</summary>
    public DateTimeOffset? SuspendedAt { get; set; }
}
