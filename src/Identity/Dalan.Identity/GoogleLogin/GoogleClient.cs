using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dalan.Identity.Users;
using Microsoft.Extensions.Options;

namespace Dalan.Identity.GoogleLogin;

/// <summary>A Google account as the login needs it (AUTH-54). <see cref="Email"/> is the verified address in lower case, or null.</summary>
internal sealed record GoogleUser(string Subject, string Name, string? Email);

/// <summary>
/// AUTH-54: the two calls of the Google OAuth web flow (OpenID Connect): the code for a token, then the user info.
/// The token is used once and forgotten. Throws <see cref="HttpRequestException"/> when Google cannot be reached or refuses.
/// </summary>
internal sealed class GoogleClient(HttpClient http, IOptionsMonitor<IdentityOptions> options)
{
    private sealed record TokenJson(string? AccessToken, string? Error);

    private sealed record UserInfoJson(string? Sub, string? Name, string? Email, bool EmailVerified);

    public async Task<GoogleUser> GetUserAsync(string code, CancellationToken cancellationToken)
    {
        var google = options.CurrentValue.Google;
        using var tokenResponse = await SendAsync(google, () => new HttpRequestMessage(HttpMethod.Post, google.TokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = google.ClientId!,
                ["client_secret"] = google.ClientSecret!,
                ["code"] = code,
                ["grant_type"] = "authorization_code",
                ["redirect_uri"] = google.CallbackUrl ?? "",
            }),
        }, cancellationToken);
        var token = await tokenResponse.Content.ReadFromJsonAsync<TokenJson>(AuthJson.Options, cancellationToken);
        if (!tokenResponse.IsSuccessStatusCode || token?.AccessToken is not { Length: > 0 } accessToken)
            throw new HttpRequestException($"Google refused the code: {token?.Error ?? tokenResponse.StatusCode.ToString()}.");

        using var infoResponse = await SendAsync(google, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, google.UserInfoUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return request;
        }, cancellationToken);
        infoResponse.EnsureSuccessStatusCode();
        var info = await infoResponse.Content.ReadFromJsonAsync<UserInfoJson>(AuthJson.Options, cancellationToken)
            ?? throw new HttpRequestException("Google sent no user info.");
        if (string.IsNullOrEmpty(info.Sub)) throw new HttpRequestException("Google sent no account id.");
        return new GoogleUser(info.Sub, (info.Name ?? "").Trim(), info.EmailVerified ? EmailAddress.Normalize(info.Email) : null);
    }

    /// <summary>A call with no answer is sent again, up to Tries times in all, like GitHub (AUTH-29). An answer, even an error, is not.</summary>
    private async Task<HttpResponseMessage> SendAsync(GoogleOptions google, Func<HttpRequestMessage> make, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = make();
            try
            {
                return await http.SendAsync(request, cancellationToken);
            }
            catch (Exception exception) when (
                exception is HttpRequestException or TaskCanceledException
                && attempt < google.Tries
                && !cancellationToken.IsCancellationRequested)
            {
            }
        }
    }
}
