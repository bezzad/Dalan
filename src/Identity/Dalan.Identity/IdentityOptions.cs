namespace Dalan.Identity;

/// <summary>Section "Identity" of the settings. Starting values are in appsettings.json; nothing here is a default.</summary>
public sealed class IdentityOptions
{
    /// <summary>Lifetime of a session token (AUTH-03).</summary>
    public int AccessTokenMinutes { get; set; }

    /// <summary>Lifetime of a refresh token, counted from its last use (AUTH-08, AUTH-09).</summary>
    public int RefreshTokenDays { get; set; }

    /// <summary>An old refresh token that comes back inside this time is only refused; later it ends the session (AUTH-10).</summary>
    public int RefreshReuseGraceSeconds { get; set; }

    /// <summary>P-256 private key, PKCS#8, base64. A secret: it lives only in the server's environment (AUTH-07).</summary>
    public string? SigningKey { get; set; }

    /// <summary>Login without SMS. Works only in the Development environment (AUTH-06).</summary>
    public bool DevLogin { get; set; }

    /// <summary>AUTH-18: phone numbers of the admins, comma separated. Only in the file or environment, never in the panel.</summary>
    public string? AdminPhones { get; set; }

    public int MaxNameLength { get; set; }

    /// <summary>Zero bits the proof of work must have (SEC-06).</summary>
    public int PowDifficultyBits { get; set; }

    public int PowChallengeSeconds { get; set; }

    public int SmsCodeDigits { get; set; }

    public int SmsCodeSeconds { get; set; }

    /// <summary>Wrong tries allowed on one code (AUTH-12).</summary>
    public int SmsCodeTries { get; set; }

    /// <summary>Time between two SMS to one number (SEC-07).</summary>
    public int SmsWaitSeconds { get; set; }

    /// <summary>SEC-07: SMS to one number in 24 hours with the short wait; after that the wait is <see cref="SmsLongWaitSeconds"/>.</summary>
    public int SmsPerPhonePerDay { get; set; }

    public int SmsLongWaitSeconds { get; set; }

    /// <summary>High on purpose: many people can share one address (SEC-08).</summary>
    public int SmsPerIpPerDay { get; set; }

    /// <summary>The SMS budget of the whole server for 24 hours (SEC-08).</summary>
    public int SmsPerDay { get; set; }

    /// <summary>AUTH-24, AUTH-25, SEC-13: the email codes, like the SMS ones above.</summary>
    public int EmailCodeDigits { get; set; }

    public int EmailCodeSeconds { get; set; }

    public int EmailCodeTries { get; set; }

    public int EmailWaitSeconds { get; set; }

    public int EmailPerAddressPerDay { get; set; }

    public int EmailLongWaitSeconds { get; set; }

    public int EmailPerIpPerDay { get; set; }

    public int EmailPerDay { get; set; }

    public int PasswordMinLength { get; set; }

    public int PasswordMaxLength { get; set; }

    /// <summary>Argon2id memory in KiB (AUTH-13).</summary>
    public int PasswordMemoryKb { get; set; }

    /// <summary>Argon2id passes (AUTH-13).</summary>
    public int PasswordIterations { get; set; }

    /// <summary>Password hashes that may run at the same time. Each one takes PasswordMemoryKb. Read once at start.</summary>
    public int PasswordHashConcurrency { get; set; }

    /// <summary>Password tries for one login name in each window (SEC-09).</summary>
    public int PasswordTries { get; set; }

    /// <summary>Password tries from one client address in each window. High: many people can share one address (SEC-09).</summary>
    public int PasswordTriesPerIp { get; set; }

    public int PasswordTriesWindowMinutes { get; set; }

    /// <summary>AUTH-21: lifetime of an access key.</summary>
    public int AccessKeyDays { get; set; }

    /// <summary>AUTH-21: access keys one user may have.</summary>
    public int MaxAccessKeys { get; set; }

    /// <summary>AUTH-27 to AUTH-29.</summary>
    /// <summary>AUTH-39: every user is a builder (bots) without the admin; sites still need a proven phone (SITE-28).</summary>
    public bool AutoBuilder { get; set; }

    /// <summary>AUTH-49: hours an email proof link works.</summary>
    public int EmailLinkHours { get; set; }

    /// <summary>NTF-16: hours the revoke link of a security alert works.</summary>
    public int RevokeLinkHours { get; set; }

    /// <summary>NTF-17: how many browsers of a user are known, so a login on them sends no alert.</summary>
    public int KnownDevicesPerUser { get; set; }

    /// <summary>AUTH-50: a site needs a national id that the check (IIdentityCheck) matches with the phone.</summary>
    public bool NationalIdCheck { get; set; }

    /// <summary>AUTH-51: what a new account gives at its first code login besides the name: "username,password,contact".</summary>
    public string? SignupFields { get; set; }

    /// <summary>AUTH-47: the longest first or last name.</summary>
    public int MaxPersonNameLength { get; set; }

    /// <summary>AUTH-31: seconds a pending merge waits for "Merge" after the proof.</summary>
    public int MergeSeconds { get; set; }

    /// <summary>AUTH-34: seconds between tries of a merge's follow-up in the other services that failed.</summary>
    public int MergeRetrySeconds { get; set; }

    /// <summary>AUTH-37: seconds of one TOTP time step.</summary>
    public int TotpStepSeconds { get; set; }

    /// <summary>AUTH-37: steps before and after now whose code is also taken (clock drift of the phone).</summary>
    public int TotpWindowSteps { get; set; }

    /// <summary>AUTH-37: one-time recovery codes given when the second factor is turned on.</summary>
    public int RecoveryCodes { get; set; }

    /// <summary>AUTH-37: minutes a login ticket waits for the code.</summary>
    public int TotpTicketMinutes { get; set; }

    /// <summary>AUTH-37: wrong codes one ticket may take; then the person logs in again.</summary>
    public int TotpMaxTries { get; set; }

    /// <summary>AUTH-44: days a trusted browser skips the second factor. 0: no browser is trusted.</summary>
    public int TrustedDeviceDays { get; set; }

    /// <summary>AUTH-36: the words that confirm "delete my account", comma separated. Compared trimmed, without regard to case.</summary>
    public string? DeleteConfirmWords { get; set; }

    /// <summary>AUTH-38: addresses or ranges one access key may have.</summary>
    public int MaxKeyAddresses { get; set; }

    /// <summary>
    /// AUTH-42: the P-256 private key that signs the ID tokens of "Login with Dalan", PKCS#8 as PEM or base64. A secret: it lives
    /// only in the server's environment. AUTH-43: each site's user ids are made from it too, so never change it on a live server.
    /// </summary>
    public string? OAuthSigningKey { get; set; }

    /// <summary>
    /// AUTH-42: with no <see cref="OAuthSigningKey"/>, the file that keeps the key the server made itself (made once, mode 600).
    /// Empty: "oauth-signing-key" in systemd's state folder ($STATE_DIRECTORY, /var/lib/dalan), else a temporary key.
    /// </summary>
    public string? OAuthKeyFile { get; set; }

    /// <summary>AUTH-41: life of an authorization code.</summary>
    public int OAuthCodeSeconds { get; set; }

    /// <summary>AUTH-42: life of an ID token and of an access token for /oauth/userinfo (a refresh token has its own, AUTH-62).</summary>
    public int OAuthTokenMinutes { get; set; }

    /// <summary>AUTH-58: how old an email or SMS proof may be for an app's method policy, unless the app set its own max_auth_age.</summary>
    public int OAuthFreshProofSeconds { get; set; }

    /// <summary>AUTH-69: failed rounds of one missing step in one authorize request before the app gets access_denied.</summary>
    public int OAuthStepTries { get; set; }

    /// <summary>AUTH-59, AUTH-69: how long the start and the step counter of one authorize request are kept.</summary>
    public int OAuthRequestMinutes { get; set; }

    /// <summary>
    /// AUTH-62: life of a refresh token family, from its login. A rotation never makes it longer: after it the person logs in
    /// again.
    /// </summary>
    public int OAuthRefreshDays { get; set; }

    /// <summary>AUTH-65: a new ID token signing key is made this many days after the newest one (0: never).</summary>
    public int OAuthKeyRotateDays { get; set; }

    /// <summary>AUTH-65: a new key is in the JWKS this long before it signs, so every client has fetched it.</summary>
    public int OAuthKeyPublishHours { get; set; }

    /// <summary>AUTH-65: a key that stopped signing stays in the JWKS this long, so the tokens it signed still check.</summary>
    public int OAuthKeyKeepDays { get; set; }

    /// <summary>AUTH-71: calls per minute of one address on authorize, token, userinfo, revoke and logout.</summary>
    public int OAuthCallsPerMinute { get; set; }

    /// <summary>AUTH-71: token calls per minute of one client, from every address together.</summary>
    public int OAuthTokenCallsPerClient { get; set; }

    /// <summary>AUTH-76: recent authorize and token results kept for each client.</summary>
    public int OAuthSignInLog { get; set; }

    /// <summary>AUTH-56: Login with Dalan apps (not sites) one owner may register.</summary>
    public int OAuthAppsPerOwner { get; set; }

    /// <summary>AUTH-56: return addresses of one app, and logout addresses of one app (each list).</summary>
    public int OAuthAppAddresses { get; set; }

    /// <summary>AUTH-56: the longest name of an app (characters).</summary>
    public int OAuthAppNameLength { get; set; }

    /// <summary>AUTH-56: the longest description of an app (characters).</summary>
    public int OAuthAppDescriptionLength { get; set; }

    /// <summary>AUTH-56: the largest logo of an app (PNG, JPEG or WebP).</summary>
    public int OAuthAppLogoKb { get; set; }

    public GitHubOptions GitHub { get; set; } = new();

    /// <summary>AUTH-54.</summary>
    public GoogleOptions Google { get; set; } = new();
}

/// <summary>Section "Identity:GitHub": the GitHub OAuth app. Login with GitHub is on when the id and the secret are set.</summary>
/// <summary>AUTH-54: the Google OAuth client. Off while ClientId or ClientSecret is empty.</summary>
public sealed class GoogleOptions
{
    public string? ClientId { get; set; }

    /// <summary>A secret: it lives only in the server's environment.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>Must be one of the "Authorized redirect URIs" of the Google OAuth client.</summary>
    public string? CallbackUrl { get; set; }

    public string? AuthUrl { get; set; }

    public string? TokenUrl { get; set; }

    public string? UserInfoUrl { get; set; }

    /// <summary>Time the person has at Google before the state cookie ends.</summary>
    public int StateSeconds { get; set; }

    /// <summary>Wait for each call to Google. Short: Google may be cut off from Iran.</summary>
    public int TimeoutSeconds { get; set; }

    /// <summary>Tries of each call when Google does not answer.</summary>
    public int Tries { get; set; }

    public bool IsOn => !string.IsNullOrEmpty(ClientId) && !string.IsNullOrEmpty(ClientSecret);
}

public sealed class GitHubOptions
{
    public string? ClientId { get; set; }

    /// <summary>A secret: it lives only in the server's environment.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>Must be the same as the "Authorization callback URL" of the GitHub app.</summary>
    public string? CallbackUrl { get; set; }

    public string? WebUrl { get; set; }

    public string? ApiUrl { get; set; }

    /// <summary>Time the person has at GitHub before the state cookie ends.</summary>
    public int StateSeconds { get; set; }

    /// <summary>Wait for each call to GitHub. Short: GitHub may be cut off from Iran.</summary>
    public int TimeoutSeconds { get; set; }

    /// <summary>Tries of each call when GitHub does not answer: the link from Iran to github.com stalls now and then.</summary>
    public int Tries { get; set; }

    public bool IsOn => !string.IsNullOrEmpty(ClientId) && !string.IsNullOrEmpty(ClientSecret);
}
