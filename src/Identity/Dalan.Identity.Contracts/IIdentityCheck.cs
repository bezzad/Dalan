namespace Dalan.Identity.Contracts;

/// <summary>AUTH-50: the answer of a national id check.</summary>
public enum IdentityMatch
{
    /// <summary>The provider could not answer now; ask again later.</summary>
    Unknown = 0,
    Match = 1,
    NoMatch = 2,
}

/// <summary>
/// AUTH-50: does this national id belong to the owner of this phone (a Shahkar-type inquiry)? The built-in check says
/// <see cref="IdentityMatch.Match"/> for all; a provider is a plugin that replaces it. It only gets the two values.
/// </summary>
public interface IIdentityCheck
{
    Task<IdentityMatch> CheckAsync(string nationalId, string phone, CancellationToken cancellationToken);
}
