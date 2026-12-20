using System.Data.Common;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Dalan.Identity.OAuth;

internal sealed record SignInJson(DateTimeOffset At, string Step, string Result, string? RedirectUri, string Scopes, string Asked);

/// <summary>AUTH-76: only known fields and server-defined outcomes. Never serialize a request, response or redirect query.</summary>
internal sealed partial class SignInFilter(OAuthStore store, TimeProvider time, ILogger<SignInFilter> logger) : IEndpointFilter
{
    private sealed record Attempt(ClientRow Client, string Step, string? Callback, string Scopes, string Asked);

    public static void Authorize(HttpContext http, ClientRow client, string? callback, Dictionary<string, StringValues> query, string issuer)
    {
        string? One(string name) => AuthorizeEndpoints.One(query, name);
        var asked = new List<string>();
        if (AccountPolicies.Parse(One("dalan_account")) is { } account)
            asked.Add("dalan_account=" + AccountPolicies.Name(account));
        foreach (var name in (One("acr_values") ?? "").Split(' '))
        {
            if (MethodPolicies.FromAcr(issuer, name) is not { } method) continue;
            asked.Add("acr_values=" + MethodPolicies.Acr(issuer, method));
            break;
        }

        foreach (var prompt in (One("prompt") ?? "").Split(' ').Distinct(StringComparer.Ordinal))
            if (prompt is "none" or "login" or "consent") asked.Add("prompt=" + prompt);
        if (int.TryParse(One("max_age"), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            asked.Add("max_age=" + seconds.ToString(CultureInfo.InvariantCulture));

        http.Items[typeof(Attempt)] = new Attempt(client, "authorize", callback, KnownScopes(One("scope")), string.Join(' ', asked));
    }

    public static void Token(HttpContext http, ClientRow client, IFormCollection form, CodeRow? code = null)
    {
        // For an unauthenticated caller keep only a registered callback. A site path must first match a real code.
        var redirect = form["redirect_uri"].ToString();
        var trusted = code?.RedirectUri == redirect || (client.IsApp && OAuthApps.Matches(redirect, client.RedirectUris));
        var asked = code?.AskedAccount is { } account ? "dalan_account=" + account : "";
        http.Items[typeof(Attempt)] = new Attempt(client, "token", trusted ? redirect : null, code?.Scopes ?? KnownScopes(form["scope"]), asked);
    }

    private static string KnownScopes(string? value) => string.Join(' ', Scopes.Known((value ?? "").Split(' ')));

    // Callback query strings can themselves contain credentials. Preserve the exact path and final slash.
    public static string? DisplayUrl(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        var end = url.AsSpan().IndexOfAny('?', '#');
        var path = end < 0 ? url : url[..end];
        return Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            && uri.UserInfo.Length == 0 && path.All(ReturnAddress.IsPlain) ? path : null;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var answer = await next(context);
        var http = context.HttpContext;
        if (http.Items[typeof(Attempt)] is not Attempt attempt) return answer;
        var value = (answer as IValueHttpResult)?.Value;
        var result = value switch
        {
            ConsentAnswer => "consent",
            StepAnswer step => step.Step.Reason,
            RedirectAnswer back => back.Outcome,
            TokenJson => "ok",
            ErrorJson error => error.Error,
            OAuthErrorJson error => error.Error,
            CallbackError error => error.Error,
            _ => "error",
        };
        var entry = new SignInJson(time.GetUtcNow(), attempt.Step, result, DisplayUrl(attempt.Callback),
            (value as TokenJson)?.Scope ?? attempt.Scopes, attempt.Asked);
        // An exchange may already have spent the one-use code. A diagnostics failure must not lose its reply.
        try
        {
            await store.RecordSignInAsync(attempt.Client, entry, http.RequestAborted);
        }
        catch (DbException)
        {
            RecordFailed(logger);
        }

        return answer;
    }

    [LoggerMessage(LogLevel.Warning, "Could not store a Login with Dalan result.")]
    private static partial void RecordFailed(ILogger logger);
}
