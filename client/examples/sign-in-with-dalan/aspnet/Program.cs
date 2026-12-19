// Sign in with Dalan in ASP.NET Core, with Microsoft's OpenIdConnect handler:
//   dotnet new web
//   dotnet add package Microsoft.AspNetCore.Authentication.OpenIdConnect
// Settings (user secrets or environment): Dalan:Issuer, Dalan:ClientId, Dalan:ClientSecret.
// Register <this app>/signin-oidc as a callback URL and <this app>/signout-callback-oidc as a logout URL.
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
var dalan = builder.Configuration.GetSection("Dalan");

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie()
    .AddOpenIdConnect(options =>
    {
        options.Authority = dalan["Issuer"];          // reads <issuer>/.well-known/openid-configuration and the keys
        options.ClientId = dalan["ClientId"];
        options.ClientSecret = dalan["ClientSecret"];
        options.ResponseType = "code";                // authorization code; PKCE (S256) is on by default
        options.ResponseMode = "query";               // Dalan sends the code in the query, not as a form post
        options.MapInboundClaims = false;             // keep "sub" and "name" as Dalan names them
        options.TokenValidationParameters.NameClaimType = "name";
        options.SaveTokens = true;                    // keeps the ID token, so logout can send id_token_hint
        // Scopes: "openid" and "profile" are there by default. Add "email" to ask for the email too.
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

// The handler checked the ID token (signature, iss, aud, exp, nonce). "sub" is the person's stable id in this app.
app.MapGet("/", (HttpContext http) => Results.Json(new { sub = http.User.FindFirst("sub")?.Value, name = http.User.Identity?.Name }))
    .RequireAuthorization();
app.MapGet("/logout", () => Results.SignOut(new AuthenticationProperties { RedirectUri = "/" },
    [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]));

app.Run();
