using Dalan.Identity.Account;
using Dalan.Identity.Data;
using Dalan.Identity.EmailLogin;
using Dalan.Identity.Passwords;
using Dalan.Identity.SmsLogin;
using Dalan.Identity.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.Signup;

/// <summary>AUTH-51: what a code login of a new phone or email sends besides the name.</summary>
internal sealed record SignupRequest(string? Username, string? Password, string? Email, string? Phone);

/// <summary>AUTH-51: the checked sign-up values; null where the setting does not ask for them.</summary>
internal sealed record SignupValues(string? Username, string? PasswordHash, string? Email, string? Phone);

/// <summary>
/// AUTH-51: the sign-up fields of Identity:SignupFields ("username", "password", "contact"). <c>byPhone</c>: the code came
/// by SMS, so the other way is an email; else it is a phone.
/// </summary>
internal sealed class SignupFields(IDbContextFactory<IdentityDb> dbFactory, PasswordHasher hasher, IOptionsMonitor<IdentityOptions> options)
{
    public async Task<(IResult? Error, SignupValues Values)> CheckAsync(SignupRequest? request, bool byPhone, CancellationToken cancellationToken)
    {
        var settings = options.CurrentValue;
        var asked = (settings.SignupFields ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var none = new SignupValues(null, null, null, null);
        if (asked.Length == 0) return (null, none);

        var wantsUsername = asked.Contains("username");
        var wantsPassword = asked.Contains("password");
        var wantsContact = asked.Contains("contact");
        var username = request?.Username?.Trim() ?? "";
        var password = request?.Password ?? "";
        var contact = (byPhone ? request?.Email : request?.Phone)?.Trim() ?? "";
        if ((wantsUsername && username.Length == 0) || (wantsPassword && password.Length == 0) || (wantsContact && contact.Length == 0))
        {
            var fields = string.Join(", ", asked.Select(field => field == "contact" ? byPhone ? "email" : "phone" : field));
            return (AuthJson.BadRequest("signup_required",
                $"This is a new account. Send the same call again with \"name\" and {fields} to sign up."), none);
        }

        if (wantsUsername && !AccountEndpoints.UsernameShape().IsMatch(username))
            return (AuthJson.BadRequest("bad_username", "A username has 5 to 32 characters of a-z, 0-9 and _, starting with a letter."), none);
        if (wantsPassword && (password.Length < settings.PasswordMinLength || password.Length > settings.PasswordMaxLength))
            return (AuthJson.BadRequest("weak_password",
                $"A password has {settings.PasswordMinLength} to {settings.PasswordMaxLength} characters."), none);

        string? email = null, phone = null;
        if (wantsContact && byPhone && (email = EmailAddress.Normalize(contact)) is null) return (EmailLoginEndpoints.BadEmail(), none);
        if (wantsContact && !byPhone && (phone = PhoneNumber.Normalize(contact)) is null) return (SmsLoginEndpoints.BadPhone(), none);

        if (wantsUsername)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            // Unique without regard to case, like the index on lower(username).
            if (await db.Database.SqlQuery<int>(
                    $"SELECT count(*)::int AS \"Value\" FROM identity.users WHERE lower(username) = lower({username})")
                    .SingleAsync(cancellationToken) > 0)
                return (UsernameTaken(), none);
        }

        return (null, new SignupValues(wantsUsername ? username : null,
            wantsPassword ? await hasher.HashAsync(password) : null, email, phone));
    }

    public static IResult UsernameTaken() =>
        AuthJson.Error(StatusCodes.Status409Conflict, "username_taken", "Another user has this username. Choose another one.");
}
