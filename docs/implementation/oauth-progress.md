# Login with Dalan: progress of the OpenID Connect provider project

This file is enough to continue the work in a new session with any model or account. Update it after every milestone.
It holds no token, key or secret.

## Original requirements

Text of the owner's request (2026-12-18), kept as given:

> هدف کلی (پروژه‌ی چندمرحله‌ای): کامل کردن Dalan به‌عنوان OAuth 2.0 / OpenID Connect identity provider خودخدمت و آماده‌ی تولید.
>
> قوانین باید این‌ها را پوشش دهند: (الف) سیاست حساب per client با پنج مقدار ANY_DALAN_ACCOUNT, VERIFIED_EMAIL, VERIFIED_PHONE, VERIFIED_EMAIL_OR_PHONE, VERIFIED_EMAIL_AND_PHONE؛ truth table همه‌ی ترکیب‌های ایمیل/تلفن (نبود، تأییدنشده، تأییدشده)؛ اجرای سمت سرور؛ پارامتر درخواست هرگز نتواند سیاست را ضعیف کند؛ مهاجرت سازگار با عقب برای clientهای فعلی (رفتار مؤثر قبلی حفظ شود). (ب) سیاست روش احراز هویت جدا از وضعیت تأیید: ANY_SUPPORTED_METHOD, EMAIL_AUTHENTICATION, PHONE_AUTHENTICATION, EMAIL_OR_PHONE_AUTHENTICATION, BOTH_EMAIL_AND_PHONE_AUTHENTICATION فقط برای روش‌هایی که Dalan واقعاً دارد؛ fresh auth؛ auth_time, max_age, prompt (none/login), acr, amr با مقادیر استاندارد RFC 8176 (مثلاً sms، otp) و هر افزونه‌ی Dalan مستند شود؛ step-up امن؛ هیچ شواهد جعلی؛ ترکیب‌های متناقض در داشبورد و سرور رد شوند. (ج) تجربه‌ی کاربر: سناریوهای A..F (فقط مرحله‌های تأیید ناقص خواسته شود، ادامه‌ی خودکار تراکنش OAuth اصلی، نمایش هویت برنامه و دلیل، لغو، جلوگیری از حلقه، prompt=none، عدم ادغام خودکار حساب بر اساس ایمیل/تلفن). (د) قرارداد claim: iss, sub پایدار, aud, exp, iat, nonce, auth_time, acr, amr, email, email_verified, phone_number, phone_number_verified + یک claim با namespace مبتنی بر دامنه‌ی واقعی Dalan (از معماری موجود تعیین کن، نه placeholder) برای شواهد سیاست (account_requirement, satisfied, authentication_requirement, satisfied, phone_verified, email_verified) بدون افشای شماره/ایمیل؛ انتشار داده‌ی شخصی فقط با scope و consent؛ refresh سیاست را دوباره بسنجد و هرگز fresh auth نشان ندهد؛ رفتار هنگام تغییر/حذف/ابطال تأیید تماس؛ انقضا و ابطال توکن. اگر توکن دسترسی opaque است، jwt نکن. (ه) سخت‌سازی: redirect URI، یک‌بارمصرف و انقضای code، PKCE، state/nonce، iss/aud، کلید امضا و rotation، client auth، session fixation، CSRF، OTP، rate limit، account enumeration، replay رفرش، consent، audit، عدم لاگ راز. (و) داشبورد توسعه‌دهنده، مستندات عمومی، بخش «Built with Dalan». هر قانون یک تست دارد (CLAUDE.md قانون ۹ و ۱۱).
>
> متن اصلی نیازمندی: توسعه‌دهنده‌ی شخص ثالث بتواند بدون سورس و بدون کمک تیم Dalan یکپارچه شود. RFCها: OIDC Core 1.0, Discovery 1.0, RFC 6749, 7636, 7009, 8176, 9700. فازها: 0 کشف و تداوم؛ 1 IdP کامل؛ 2 سیاست حساب؛ 3 سیاست روش احراز؛ 4 تجربه‌ی کاربر؛ 5 claims؛ 6 داشبورد؛ 7 امنیت و دیتابیس؛ 8 مستندات عمومی (۲۳ بخش: What is Sign in with Dalan, Quick start, Create app, Callback URLs, Client ID/secret, Public vs confidential, Code+PKCE, Policies, Scopes, Consent, ID/access tokens, Claims reference, UserInfo, Refresh, Logout/revocation, Discovery, JWKS validation, Errors, Security, Troubleshooting, Examples, Migration guide, FAQ؛ مثال‌های کاری JS/TS، ASP.NET Core، مرورگر public PKCE، cURL؛ فقط رفتار واقعی)؛ 9 مثال‌های کاربردی سیاست و جدول مقایسه؛ 10 تست‌ها (واحد، یکپارچه، مهاجرت، پروتکل، OIDC، e2e مرورگر، UI دسکتاپ و موبایل، مثال‌های مستندات، امنیتی؛ همه ترکیب‌ها؛ هرگز تست اجرانشده را پاس گزارش نکن)؛ 11 بخش «Built with Dalan» قابل گسترش (Levelwise اولین نمونه‌ی واقعی؛ Valorians را دست نزن)؛ 12 گیت تکمیل Dalan؛ 13 یکپارچه‌سازی واقعی Levelwise مثل توسعه‌دهنده‌ی مستقل بدون هیچ استثنا؛ 14 حلقه‌ی بازخورد مستندات؛ 15 نمونه‌ی showcase منتشرنشده؛ 16 گزارش نهایی.

Work rules of the owner: never build or test on the owner's PC; a worktree on fresh main; PR to main; merge with
`scripts/pr-merge.sh` after green `pr-checks`; no Claude signature or Co-Authored-By in PRs and commits; never restart
the dalan service; never edit `docs/UI.md`, `ui/tokens.css`, `ui/controls.css`; clean the worktree and the branch.
Decide alone and record the decision here; do not ask.

## What exists today (audit, 2026-12-18, main `b92384b9`)

Code: `src/Identity/Dalan.Identity/OAuth/` (`AuthorizeEndpoints.cs`, `TokenEndpoints.cs`, `OAuthStore.cs`, `OAuthKey.cs`,
`ClientEndpoints.cs`, `ReturnAddress.cs`, `ProxyLogin.cs`), page `client/src/authorize.ts`, tests
`tests/Dalan.Identity.Tests/OAuth*.cs`. Rules AUTH-40 to AUTH-43, AUTH-55, SITE-26, SITE-39, CLI-97.

| Part | State | Where / note |
|---|---|---|
| Authorize, code flow | Done | `POST /oauth/authorize` from Dalan's own page; `response_type=code` only, `response_mode=query` |
| PKCE S256 | Done, required | 43-char challenge, verifier 43–128, constant-time compare |
| Code one use, expiry, replay | Done | 60 s (`Identity:OAuthCodeSeconds`), hashed; second use deletes its tokens |
| Token endpoint | Partial | `authorization_code` and `refresh_token` (AUTH-62); wrong client auth still answers 400 `invalid_grant`, RFC says 401 `invalid_client` (AUTH-66) |
| Confidential client auth | Done | `client_secret_basic`, `client_secret_post`; secret SHA-256 (sites and confidential apps) |
| Public clients | Done (AUTH-56) | apps of type `public`: `client_id` only (`none` in discovery), PKCE binds the code; a sent secret is refused |
| Clients outside Dalan sites | Done (AUTH-56) | apps: `dln_` id, owner API `/api/oauth/apps`, name, description, logo, allowed scopes; site clients unchanged |
| Return address check | Done | sites: prefix of the site URL + parsed check; apps: exact registered strings, loopback `http` on any port (`OAuth/OAuthApps.cs`) |
| ID token | Done (AUTH-61, AUTH-68, AUTH-70, AUTH-73) | RS256 (new clients) or ES256; `iss`, `aud`, `sub`, `iat`, `nbf`, `exp`, `nonce`, `auth_time`, `acr`, `amr`, profile, email, phone, policy claim; no `azp` (one audience) |
| Access token | Done, opaque | hashed, 10 min (`Identity:OAuthTokenMinutes`); keep opaque |
| UserInfo | Done | GET/POST, Bearer; current account values within consent; policy claim (AUTH-70) |
| Discovery | Done | `issuer` = `Admin:SiteUrl`; scopes, claims, acr/amr, prompt, revocation and end session endpoints; no `authorization_response_iss_parameter_supported` yet (AUTH-66) |
| JWKS | Done (AUTH-65) | RFC 7638 `kid`; current, next (published first) and recent keys |
| Signing key | Done (AUTH-65) | root = `Identity:OAuthSigningKey` or the state file (never rotates: `sub` key, session tokens, sealing key); ID token keys rotate in `identity.oauth_keys` |
| `sub` | Done | pairwise HMAC(site, user id) |
| Consent | Done | per user and client, scopes and the email tick; owner change asks again; list and remove in Login and security |
| Scopes | Done (AUTH-61, AUTH-62) | `openid`, `profile`, `email`, `phone` (app switch + tick), `offline_access`; unknown scopes dropped |
| Refresh tokens | Done (AUTH-62) | opaque, hashed, rotated, family = code, replay ends the family, absolute life |
| Revocation (RFC 7009) | Done (AUTH-63) | `POST /oauth/revoke`; consent removal, client off, suspension end tokens at once |
| Logout / end session | Done (AUTH-64, AUTH-56) | `/oauth/logout` page + `POST /oauth/logout`; return address = the site's addresses, or an app's registered logout addresses (exact) |
| `prompt` | Done (AUTH-59, AUTH-69) | `none` (no screen; `login_required`, `consent_required`, `interaction_required`), `login`, `consent`; `none` with another value is `invalid_request` |
| `max_age`, `acr_values` | Done (AUTH-59) | `acr_values` of this issuer only make the method policy stronger; others ignored |
| `auth_time`, `amr`, `acr` | Done (AUTH-68) | proof log `identity.session_proofs`; kept on the code; ID token only (userinfo does not repeat them) |
| Account policy | Done (AUTH-57, sites and apps) | `OAuth/AccountPolicy.cs`; checked at authorize and token; checked again on each refresh (AUTH-62) |
| Method policy, step-up | Done (AUTH-58, AUTH-60, AUTH-67, sites and apps) | `OAuth/MethodPolicy.cs`, `OAuth/MissingSteps.cs`, `POST /api/account/proof` |
| `iss` in the authorization response (RFC 9207) | Missing | — |
| CSRF on the consent post | Done | Origin check + SameSite=Strict session cookie |
| Rate limits on OAuth endpoints | Done (AUTH-71) | `Identity:OAuthCallsPerMinute` 60 per address, `Identity:OAuthTokenCallsPerClient` 600 per client |
| Access log / audit | Done | every authorize, token, userinfo call in the access log; client on, off, new secret in the audit log |
| Developer dashboard | Implemented (CLI-190) | Site switches, standalone app management, credentials, rules, scope-aware preview and client-specific connection instructions |
| Public docs | Done (CLI-191) | `/guide/login`: site steps, then a bilingual reference with 23 anchors and the example sources; `/llms.txt` |
| Built with Dalan | Done (CLI-192) | from `client/public/built-with-dalan.json`; only published entries; Levelwise unpublished until its live integration |

Compliance today, honestly: a working subset of OIDC Core 1.0 (code flow, confidential site clients), Discovery 1.0
(partial metadata), RFC 6749 (code grant only, error code of client auth differs), RFC 7636 (S256 only, required).
Not implemented: RFC 9207, RP-Initiated Logout, key rotation. (RFC 7009, RFC 8176 `amr` and the RFC 9700 refresh rules are
built since; see Completed.)
No claim of conformance (no OpenID certification run).

## Architecture decisions

1. **Two client kinds.** Site clients (AUTH-40) stay as they are. New "apps" (AUTH-56) for third parties: random
   `dln_` id, exact registered return addresses (RFC 9700 4.1.3), loopback with any port (RFC 8252 7.3), confidential or
   public, PKCE always. Reason: Levelwise and other third parties do not live on a Dalan site.
2. **Policies on the client row**, enforced by the server at authorize, token and refresh. Requests can only add.
   Migration gives every existing client `ANY_DALAN_ACCOUNT` + `ANY_SUPPORTED_METHOD` (today's effective behavior).
3. **Verified = Dalan's own proof**: `email_verified_at`/`phone_verified_at` set; "unverified" = only
   `unverified_email`/`unverified_phone` (AUTH-48).
4. **Method proofs**: email code or link = email; SMS code = phone. Password, GitHub, Google, passkey and trusted device
   never count as email or phone proof. A new per-session proof log (method, time) is the only source of `amr` and
   `auth_time`; nothing is inferred.
5. **No contradictory pairs exist logically** (both policies are requirements that add up; for example
   `VERIFIED_EMAIL` + `PHONE_AUTHENTICATION` simply needs both). "Contradictory" is defined as: a method this server
   has turned off, or an unknown value. Those are refused on save and at authorize (`temporarily_unavailable`).
6. **`acr`** = the met method policy, `https://dalanet.ir/acr/<policy-in-dashes>`. **`amr`** = RFC 8176 `pwd`, `sms`,
   `otp`, `mfa` plus Dalan's own `email`, `github`, `google`, `totp` (listed in discovery and docs).
7. **Policy claim** `https://dalanet.ir/policy` (issuer `Admin:SiteUrl` = `https://dalanet.ir` + `/policy`): booleans and
   the policy names, never an address or number. The user's list had "satisfied" twice; it is
   `account_satisfied` and `authentication_satisfied`.
8. **Phone**: only with scope `phone`, the app's "may ask for the phone" switch and the user's tick (off by default).
   This changes AUTH-43 ("never the phone"); rule 5 of CLAUDE.md is about bots and stays. The owner asked for
   `phone_number` in the claim contract.
9. **Refresh**: only with `offline_access` + consent; opaque, hashed, rotated, family revoke on replay; checks client,
   consent, account and account policy again; keeps the original `auth_time`/`amr`/`acr`; no `nonce`.
10. **Access token stays opaque** (owner: do not make it a JWT).
11. **Signing key rotation** with a published-before-use window. The configured key becomes the root key: it never rotates,
    keeps the `sub` key (HKDF, as before, so every `sub` stays the same), signs Dalan's session tokens and seals the rotated keys
    (AES-GCM, HKDF info `dalan:oauth-keys`). Only ID token keys rotate.
12. **Missing steps** run on Dalan's authorize page with the original query, plus a small server row per authorize
    request for the step counter (loop guard `Identity:OAuthStepTries`).
13. **Never merge** by email or phone inside a login; a contact of another account is refused (merge stays AUTH-31..34).
14. **Logout**: RP-Initiated Logout 1.0; the way back is a return address of the client (site clients: the site's addresses;
    apps: exact registered ones); Dalan's session ends only after the user's Yes.
15. **Client auth errors** move to 401 `invalid_client` (RFC 6749 5.2); AUTH-42 changed accordingly.
16. **Built with Dalan** is a part of the showcase page, with published entries from a reviewed data file (CLI-192).
17. **Placeholders**: each new rule has a skipped xUnit test in `tests/Dalan.Identity.Tests/OAuthIdpPendingTests.cs` (all replaced by real tests; the file is removed)
    so DEL-02 holds; a skipped test is never reported as passed.

New settings (rule 4, defaults from these decisions): `Identity:OAuthFreshProofSeconds` 600, `Identity:OAuthStepTries`
3, `Identity:OAuthRefreshDays` 30, `Identity:OAuthKeyKeepDays` 7, `Identity:OAuthKeyPublishHours` 24,
`Identity:OAuthCallsPerMinute` 60, `Identity:OAuthKeyRotateDays` 90.

## Completed

### Public login reference and showcase (CLI-191, CLI-192, AUTH-72)

- The original short steps stay at `/guide/login`. The new `#reference`, `#policies` and `#examples` sections use
  the public issuer. The guide loads `loginReference.ts` on demand. `/llms.txt` summarizes the same contract.
- `client/build.mjs` reads five source files from `client/examples/sign-in-with-dalan/` into
  `/examples/sign-in-with-dalan.json`. Only the browser HTML issuer placeholder is replaced on display.
  Identity tests run the Node server, browser module (in Node with a simulated tab), ASP.NET Core handler
  and cURL against Dalan on Kestrel. The tests handle the user login and consent steps.
- Public browser apps can read token and revoke responses from registered callback origins using simple form POSTs.
  No credentialed CORS. Discovery and JWKS are public. No database migrations or new settings.
- CLI-192 uses `client/public/built-with-dalan.json`. Add a real entry with `published`, `name`, local `logo`,
  HTTPS `host`, `account`, `method`, reference `section` and `en` and `fa` objects with `line`, `use` and `note`.
  Keep the file empty until Levelwise has real values. Only the Playwright fixture contains a sample.

- Phase 0 (discovery and continuity): audit above; this file; OpenSpec change `openspec/changes/m316-oauth-idp`
  with AUTH-56 to AUTH-71, CLI-190 to CLI-192, changed AUTH-42 and AUTH-43.

- Account policy (AUTH-57), milestone "account policy": enum `AccountPolicy` (five values, wire names
  `ANY_DALAN_ACCOUNT` ... `VERIFIED_EMAIL_AND_PHONE`) and the one evaluator `AccountPolicies.IsMet` in
  `src/Identity/Dalan.Identity/OAuth/AccountPolicy.cs` (verified = `email`/`phone` set with its `*_verified_at`; anything
  only in `unverified_*`, or a contact with no proof time, is unverified). Column `identity.oauth_clients.account_policy`.
  Authorize: after the login, before consent, an account that misses it gets 403 `<policy>_required` on Dalan's page
  (`verified_email_required`, `verified_phone_required`, `verified_email_or_phone_required`,
  `verified_email_and_phone_required`; text in `client/src/i18n.ts`, mapped in `loginGuide.ts`), no code and no consent are
  made; an unknown stored value returns `temporarily_unavailable` to the site. Token: checked again on the current row and
  the current account, `invalid_grant` when it fails. No query parameter is read for it. Owner API:
  `PUT /api/oauth/clients/{id}/account-policy` `{"account_policy":"VERIFIED_EMAIL"}`; unknown value 400
  `invalid_account_policy`, nothing changes; audit `oauth.account_policy`; the list and the turn-on answer carry
  `account_policy`. A site taken again by a new owner gets the default back. The site's proxy login (SITE-26) is the same client:
  checked at authorize and again when the proxy swaps its code (`ProxyLogin.RedeemAsync`). Only the owner's passkey
  return (SITE-39) is not checked.

- Method policy and the login flow (AUTH-58, AUTH-59, AUTH-60, AUTH-67, AUTH-68, AUTH-69), milestone "method policy":
  - Enum `MethodPolicy` (five wire names) and `MethodPolicies` in `OAuth/MethodPolicy.cs`: truth table, `Stronger` (a request
    only adds), `Acr`/`FromAcr` (`https://dalanet.ir/acr/<name-in-dashes>`), `IsPossible` (AUTH-67: email needs email
    login on, phone needs an SMS provider; `ISmsSender.IsOn` added, false for `NoSmsSender`).
  - Columns `oauth_clients.method_policy` (default `ANY_SUPPORTED_METHOD`) and `max_auth_age` (null = setting). Owner API
    `PUT /api/oauth/clients/{id}/method-policy` `{"method_policy":"PHONE_AUTHENTICATION","max_auth_age":600}`; errors
    `invalid_method_policy`, `invalid_max_auth_age`, `method_unavailable` (reason in the text); audit `oauth.method_policy`.
  - Proof log `identity.session_proofs` (`Sessions/SessionProofs.cs`): every login writes its method; the TOTP step adds
    `totp` (or `otp` for a recovery code); a trusted device adds none; a step-up adds `sms`/`email` to the same session; a
    merge keeps the old session's proofs. `amr` (`AuthenticationMethods.Amr`): RFC 8176 `pwd`, `sms`, `otp`, `mfa` (only
    second factor + another proof, or password + code) and Dalan's `email`, `github`, `google`, `totp`; `dev` gives
    nothing. `auth_time` = newest proof. Only an `email` proof counts for email, only `sms` for the phone; password,
    GitHub, Google, passkey, trusted device never.
  - Authorize: `prompt` (`none`, `login`, `consent`), `max_age`, `acr_values`; one row per request
    (`identity.oauth_requests`, key = SHA-256 of client, return address, state, challenge) for its start and the loop guard.
    The account policy is no longer a 403 on Dalan's page: both policies give `{"step":{client_id,url,reason,choices,email,phone}}`
    with only the missing step (`add_email`, `add_phone`, `prove_email`, `prove_phone`; two choices for "either"); the page
    (`client/src/authorize.ts`) asks it, then posts the same query again. Cancel = `deny` = `access_denied` + `state`.
    `Identity:OAuthStepTries` failed rounds of the same step end with `access_denied`. A policy that became impossible:
    `temporarily_unavailable`. prompt=login/max_age: 403 `login_again` (not 401, so the page does not refresh and retry),
    the page offers a new login.
  - Contacts inside the login: `POST /api/account/phone` and `/api/account/email` take `no_merge: true`; a contact of
    another account is 409 `contact_in_use`, no pending merge (AUTH-60). `POST /api/account/proof` `{"kind","code"}` checks a
    code sent to the account's own contact only and marks an unproven own contact proven.
  - Token: the code keeps `auth_time`, `amr` and the met policy; the ID token has `auth_time`, `acr`, `amr`; a method
    policy made stronger after the code gives `invalid_grant`. Discovery: `acr_values_supported`,
    `claims_parameter_supported: false`, `amr_values_supported`, `prompt_values_supported`.
  - Tests: `tests/Dalan.Identity.Tests/OAuthMethodPolicyTests.cs` (scenarios A, B, C, D, E, F, loop guard, amr table,
    migration), `OAuthAccountPolicyTests.cs` updated, `client/tests/loginGuide.test.ts`, browser test
    `tests/client-e2e/authorizeSteps.spec.ts` (A, C, D, E, F in both languages). The skipped placeholders of AUTH-58, 59, 60,
    67, 68, 69 are removed.

- Claims and tokens (AUTH-61, AUTH-62, AUTH-63, AUTH-70), milestone "claims and tokens":
  - Claims (`TokenEndpoints.Claims`): `email_verified`/`phone_number_verified` = Dalan's proof time (AUTH-48), never a fixed
    true; `phone_number` (E.164) only with scope `phone`, the client's switch `oauth_clients.phone_allowed` (owner API
    `PUT /api/oauth/clients/{id}/phone` `{"phone_allowed":true}`, audit `oauth.phone`; the dashboard control comes with
    CLI-190) and the user's tick on the consent (`phone`, off at first). Turning the switch off stops the phone in userinfo
    at once and at the next refresh. No `azp`: one audience.
  - Policy claim `https://dalanet.ir/policy` (`TokenEndpoints.Evidence`) in every ID token and userinfo answer:
    requirements read from the client now, `account_satisfied` from the account now, `authentication_satisfied` from the
    login's `acr` (kept on the access token, `oauth_tokens.acr`); a token with no known `acr` never counts as satisfied.
  - Refresh (`grant_type=refresh_token`): only with `offline_access` (named on the consent screen). Table
    `identity.oauth_refresh_tokens`; family = `code_hash` (also on the access tokens), so a reused code, a replayed refresh
    token or a revoke ends every token of the login. The family lives `Identity:OAuthRefreshDays` (30) from the login; a
    rotation copies the end, never extends it. Checks again: client and site owner, consent (owner and scopes), account not
    suspended, account policy, method policy covers. Keeps `auth_time`, `amr`, `acr`; no `nonce`; `scope` may shrink
    (no `openid` = no ID token), wider is `invalid_scope` and the token is not spent.
  - Revocation `POST /oauth/revoke` (RFC 7009): client auth as the token step; wrong = 401 `invalid_client` (+ `WWW-Authenticate:
    Basic` after Basic); refresh token = its family; access token = only it; unknown or another client's = 200, nothing changes.
  - Account events: consent removed, client off, site taken by a new owner (`TurnOnAsync`), admin suspension
    (`UserAdmin.SetSuspendedAsync`) delete the tokens at once; delete = cascade. Userinfo also needs the client row on and its
    site the owner's.
  - Discovery: `scopes_supported` + `phone`, `offline_access`; `grant_types_supported` + `refresh_token`; `claims_supported` +
    `phone_number`, `phone_number_verified`, the policy claim; `revocation_endpoint`, `revocation_endpoint_auth_methods_supported`.
  - Consent screen (`client/src/authorize.ts`): phone tick (`consentPhone`), "Staying connected without a new login" item for
    `offline_access`; the "never your phone" line only when the phone is not asked. `/guide/login` texts follow.
  - Claims reference draft: `docs/implementation/oauth-claims.md` (type, where, scope, life of each claim and token).
  - Tests: `tests/Dalan.Identity.Tests/OAuthTokenTests.cs` (claims and iss/aud check, opaque access token, phone scope/switch/
    tick, email proof and changed contact, policy claim, discovery, refresh rotation/replay/reused code/policies/scope/other
    client/expiry, revoke, account events, ticks taken back, no token in the log, migration); `OAuthFlowTests.cs` adjusted
    (the policy claim names `email_verified`/`phone_verified`; `refresh_token` is now a grant). Placeholders of AUTH-61, 62, 63,
    70 removed.

- Logout and signing keys (AUTH-64, AUTH-65), milestone "logout and keys":
  - Keys (`OAuth/SigningKeys.cs`): table `identity.oauth_keys` (kid, sealed private key or null for the root, created_at,
    active_from). At the first start the root key gets its row and signs as before. Every `Identity:OAuthKeyRotateDays` (90, 0 =
    never) a new P-256 key is made and published at once; it signs only `Identity:OAuthKeyPublishHours` (24) later; a key that
    stopped signing stays in the JWKS `Identity:OAuthKeyKeepDays` (7), then its row (and private part) is deleted. Rows are
    read again each minute; rotation happens on the next JWKS or token call (no background job). The root key keeps `sub`,
    session tokens and the sealing key; the JWKS never has `d`.
  - Logout (`OAuth/LogoutEndpoints.cs`, page `oauthLogout` in `client/src/public.ts`, address `/oauth/logout`): `id_token_hint`
    checked against the published keys and the issuer (an old one is fine), its `aud` is the client; `client_id` must match;
    `post_logout_redirect_uri` must be a return address of that client's site (`ReturnAddress.Check`, Site or Local), else
    `invalid_post_logout_redirect_uri` on Dalan's page; `state` goes back. Logged in: the question (app, its address, the name);
    Yes ends this browser's session (`SessionTokens.SignOutAsync`, access log) and returns; No returns. A hint of another person
    asks nothing and ends nothing. No session: back at once, or "logged out". Same-Origin check as the consent post.
    Discovery `end_session_endpoint`.
  - Tests: `OAuthTokenTests.AUTH65_*` (rotation keeps `sub`, publish window, old key kept then gone, sealed in the database, off
    with 0), `OAuthLogoutTests.cs` (Yes/No with state, foreign address, no client, forged hint, other client, other origin,
    another person's hint, visitor), `client/tests/oauthLogout.test.ts`. Placeholders of AUTH-64, AUTH-65 removed.

- Dashboard for site clients (CLI-190, part 1), milestone "dashboard rules":
  - The Login with Dalan card of an app's page (`client/src/appPage.ts`) now holds, for its owner only (the server lists only
    the owner's clients): Security (New secret asks first, what it and the off switch end), the rules form
    (`client/src/oauthCard.ts`): Account requirements and Authentication for this login as radio cards (five each, one plain
    line each, `.radio-card.choice`), proof age in minutes or exact seconds (empty = `Identity:OAuthFreshProofSeconds`), "The app may ask for
    the phone number", a live summary (`role=status`) and a preview (who can log in, the steps a person may be asked for, the
    ID token claims, the personal data the app gets); Save is primary only while something changed (CLI-77) and sends only
    one owner request to `PUT /api/oauth/clients/{id}/rules` (account_policy, method_policy, max_auth_age, phone_allowed).
    The server validates the whole form before one transaction, including withdrawal of phone access. The individual APIs
    remain available. Rotating the secret keeps the pending edits. The secret can be dismissed and is never reloaded.
    "Connect your app" shows the endpoints, PKCE, confidential client authentication, return hosts and the guide.
    The preview lists scopes from the server, including phone only when enabled. When only one of SMS and email is
    available, the "either" rule previews the available method. Logic in `client/src/oauthPolicy.ts`.
  - Contradictions (AUTH-67): `GET /api/oauth/clients` now also answers `methods {sms, email}` and `fresh_proof_seconds`; a
    method this server cannot do is a disabled card with its reason and is never sent. The server still refuses it
    (`method_unavailable`, mapped to a text). A saved rule that became impossible shows a warning on the card.
  - Site clients use their site name as client id.
    The active return origins are from the same site directory as authorize. Localhost over HTTP is also accepted for tests.
  - Tests: `client/tests/oauthPolicy.test.ts` (choices, truth table = server, code age, summary/preview, Save state, helpers),
    `tests/client-e2e/oauthRules.spec.ts` (credentials, save, errors, Persian digits, alignment and fit at 320/375/740/1280 px,
    both languages and themes), `alignment.spec.ts`, `OAuthMethodPolicyTests.AUTH67_*`, Development gallery and the
    `dashboard-login` visual fixture. The CLI-190 placeholder is removed.

- Apps that are not Dalan sites (AUTH-56, AUTH-57 for apps), milestone "provider core: apps" (backend only; the screens are
  CLI-190 part 2):
  - Same table: `identity.oauth_clients` gets `kind` (`site`/`app`), `client_type` (`confidential`/`public`), `name`,
    `description`, `redirect_uris`, `post_logout_redirect_uris`, `allowed_scopes` (null = every scope, the site clients),
    `logo`, `logo_type`. Every code, token, consent, policy and the step flow work for apps with no new path. Reason: one
    place for every client; the tokens tables already key on `client_id`.
  - `OAuth/OAuthApps.cs`: kinds, `LiveAsync` (an app by its row; a site client only while its site is its owner's), address
    rules (`https://`, or `http://` on 127.0.0.1, [::1] or localhost; plain characters, no `#`, no user part), exact match,
    loopback any port (same host, path and query), the logo type from its first bytes (no SVG).
  - Owner API (`OAuth/AppEndpoints.cs`, session or access key, access log on every call): `GET/POST /api/oauth/apps`,
    `GET/PUT/DELETE /api/oauth/apps/{id}`, `POST /api/oauth/apps/{id}/secret` (confidential only; public 400 `public_client`),
    `PUT/DELETE /api/oauth/apps/{id}/logo` (raw body). Create: approved builder or admin (403 `not_builder`); errors
    `invalid_name`, `invalid_description`, `invalid_client_type`, `invalid_redirect_uri`, `invalid_post_logout_redirect_uri`,
    `invalid_scope`, `too_many_addresses`, 409 `too_many_apps`; edit with another type 400 `client_type_fixed`; another
    person's app 404 `app_not_found`. Audit: `oauth.app.create`, `oauth.app.edit`, `oauth.app.logo`, `oauth.app.delete`,
    `oauth.secret` (target `app <id>`). Public logo: `GET /oauth/apps/{id}/logo` (`nosniff`, 5 minutes cache).
  - The rules doors (`/api/oauth/clients/{id}/rules`, `account-policy`, `method-policy`, `phone`) take an app id too and
    answer the app as in its list; the site list `GET /api/oauth/clients` still lists sites only, so the site card is unchanged.
  - Authorize: an app returns only to a registered address; the consent has `app_name`, `app_description`, `app_logo` and
    `url` = the host it returns to; the scopes are cut to the allowed ones. Token: a public app sends only `client_id`; a
    scope the owner took away refuses the code and the refresh (`invalid_grant`). Userinfo and revoke find apps by their row.
    Logout: an app's registered logout addresses only; `app_name` in the question. "Sites you allowed" gives an app's `name`
    and host. Discovery adds `none` to both auth method lists. Deleting an app ends its consents, codes and tokens in one
    transaction.
  - Settings (rule 4): `Identity:OAuthAppsPerOwner` 20, `OAuthAppAddresses` 10, `OAuthAppNameLength` 60,
    `OAuthAppDescriptionLength` 300, `OAuthAppLogoKb` 256.
  - Tests: `tests/Dalan.Identity.Tests/OAuthAppTests.cs` (registration, owner only, wrong addresses, limits, exact return,
    confidential and public token, loopback port, allowed scopes, edit and fixed type, new secret, delete, allowed list,
    logout, logo, AUTH-57 per app, migration and rollback). The AUTH-56 placeholder is removed; the revoke discovery test now
    lists `none`.

- Independent app dashboard (CLI-190 part 2, task 4.1b). My apps registers public or confidential clients and opens
  `/dashboard/apps/<client_id>` for each owner. The app API handles details, exact addresses, scopes, logo, secret and
  deletion. Registration shows a confidential app's one-time secret before uploading the logo. The owner can still
  copy it if the upload stalls or fails. Field errors from the server keep the draft and focus the affected field.
  The rules use the existing client endpoint. The preview follows the selected scopes and the phone switch.
  Consent shows the app identity together with the actual return host.
  Coverage lives in `client/tests/oauthApps.test.ts` and `tests/client-e2e/oauthApps.spec.ts`. The advisory captures
  include `dashboard-apps`, `dashboard-create-login`, `dashboard-login-app`, `authorize-app`, the site rules and the gallery.

## Pending

Phases 1–16 of the request. Order of the next milestones (`openspec/changes/m316-oauth-idp/tasks.md`):
1. Done: provider core (AUTH-56, AUTH-66, AUTH-71).
2. Done: claims, `phone`, policy claim, refresh, revoke, account events and both dashboard policies for site clients.
3. Done: logout (AUTH-64) and key rotation (AUTH-65).
4. Done: public docs with CI-run examples (CLI-191) and Built with Dalan (CLI-192).
5. Levelwise integration from the public docs only; doc feedback loop; unpublished showcase example; Dalan
   completion gate; final report. Never touch Valorians.

## Modified files

Step 1 (this change): `openspec/changes/m316-oauth-idp/*` (new), `docs/implementation/oauth-progress.md` (new),
`tests/Dalan.Identity.Tests/OAuthIdpPendingTests.cs` (new). No product code.

Account policy: `src/Identity/Dalan.Identity/OAuth/AccountPolicy.cs` (new), `OAuthStore.cs`, `AuthorizeEndpoints.cs`,
`TokenEndpoints.cs`, `ClientEndpoints.cs`, `ProxyLogin.cs`, `Data/Migrations/20261218120000_OAuthAccountPolicy.cs` (new),
`client/src/authorize.ts`, `loginGuide.ts`, `i18n.ts`, `client/tests/loginGuide.test.ts`,
`tests/Dalan.Identity.Tests/OAuthAccountPolicyTests.cs` (new; the AUTH-57 placeholder removed),
`tests/Dalan.Sites.Tests/ProxyLoginTests.cs` (proxy keeps the policy).

## Migrations

`20261219120000_OAuthApps` (raw SQL): the app columns on `identity.oauth_clients` (see Completed) with CHECKs on `kind`,
`client_type` and "a site is confidential". Every existing row becomes a confidential site client with no addresses and
every scope: its behavior before. Down deletes the apps with their consents, codes and tokens, then drops the columns (the
old binary never read them). Tested by `AUTH56_migration_keeps_site_clients_as_they_are_and_rolls_back`.

`20261218150000_OAuthKeys` (raw SQL): table `identity.oauth_keys`; the root row is written by the server at its first start
(no private part). Down drops it; the old binary signs with the root key, which never changed.

`20261218140000_OAuthTokens` (raw SQL): `oauth_clients.phone_allowed`, `oauth_consents.phone`, `oauth_codes.phone`,
`oauth_tokens.phone` (all `false` by default, so nothing new goes out for existing rows), `oauth_tokens.acr` (null for older
tokens: policy claim says not satisfied), indexes on `oauth_tokens (user_id, client_id)` and `(client_id)`, table
`identity.oauth_refresh_tokens` (cascade with the user). Down drops them (tested by
`AUTH62_migration_adds_the_refresh_tokens_with_nothing_new_on_and_rolls_back`). The old binary never read them.

`20261218120000_OAuthAccountPolicy` (raw SQL, no snapshot change): `ALTER TABLE identity.oauth_clients ADD COLUMN
account_policy text NOT NULL DEFAULT 'ANY_DALAN_ACCOUNT'` + `CHECK` (`ck_oauth_clients_account_policy`) on the five names.
Every existing row becomes `ANY_DALAN_ACCOUNT`, the behavior before the rule. Rollback: Down drops the constraint and the
column (tested); the binary before this change never read the column, so the old binary runs on the new schema too.
Tested by `AUTH57_migration_keeps_old_clients_any_account_and_rolls_back`.

`20261218130000_OAuthMethodPolicy` (raw SQL): `oauth_clients.method_policy` (default `ANY_SUPPORTED_METHOD`, CHECK on the five
names) and `max_auth_age` (null, CHECK > 0); table `identity.session_proofs` (cascade with the session; every live session
gets one proof: its own method at its start, which the row already records, so nothing is invented); table
`identity.oauth_requests`; `oauth_codes.auth_time`, `amr`, `acr` (null for older codes: no `acr` check, no claims).
Down drops them all (tested by `AUTH58_migration_keeps_old_clients_any_method_gives_sessions_their_proof_and_rolls_back`).

All planned tables are built.

## Test results

Docs, examples, Built with Dalan and CORS (CLI-191, CLI-192, AUTH-72) in [PR 656](https://github.com/bezzad/Dalan/pull/656):
on [`7b1cfd58`](https://github.com/bezzad/Dalan/actions/runs/50491397571) every pr-checks job passed, including
`Dalan.Identity.Tests` with `OAuthExampleTests` (the Node, browser, ASP.NET and cURL examples run against a real Dalan)
and the Browser tests with `built.spec.ts` and the CLI-192 alignment cases. ui-test passed. Earlier pushes fixed CA2026
and CA1861 in `OAuthExampleTests.cs`, and the showcase specs, where the app's service worker answered
`built-with-dalan.json` past `page.route` (now `serviceWorkers: "block"`). Merged as `63b029a8`; live in `v1.372.0`:
`/guide/login` and `/built-with-dalan.json` answer 200 and `/oauth/jwks` sends `Access-Control-Allow-Origin: *`.

Hardening (AUTH-66, AUTH-71) in [PR 655](https://github.com/bezzad/Dalan/pull/655): on
[run 50488123569](https://github.com/bezzad/Dalan/actions/runs/50488123569) every pr-checks job passed, with the 17 cases
of `OAuthHardeningTests`. Earlier pushes fixed CA1861 and five older tests that still expected 400. Merged as `fb5b3873`;
live in `v1.371.0`: discovery has `authorization_response_iss_parameter_supported: true`.

App dashboard (CLI-190 part 2) in [PR 654](https://github.com/bezzad/Dalan/pull/654): every pr-checks job and ui-test passed
on [run 50486071455](https://github.com/bezzad/Dalan/actions/runs/50486071455). Merged as `c2c04b81`.
No local build or tests for any of these.

Apps (AUTH-56) in [PR 647](https://github.com/bezzad/Dalan/pull/647): on [`382c6057`](https://github.com/bezzad/Dalan/actions/runs/50437919535)
every pr-checks job passed, including `Dalan.Identity.Tests` with `OAuthAppTests` and the migration test. Earlier pushes
fixed a tuple element named `Rest` (CS8126), `GetAccessAsync` on `IUserDirectory`, and two setting descriptions (ADM-19).
Merged as `8bfab7e4`; live in `v1.366.0`: `/api/oauth/apps` answers 401 without a login and discovery lists `none`.
No local build or tests.

Dashboard rules in [PR 639](https://github.com/bezzad/Dalan/pull/639). The two translations describe localhost over
HTTP without a literal URL. On [`18f4d0b3`](https://github.com/bezzad/Dalan/actions/runs/50430064988), all 514 client
tests passed, including unchanged CLI-03 and the design-system checks. In Chromium, 740 tests passed, including all
30 OAuth rules cases, and 3 unrelated tests were skipped. Both builds flagged CA1859 on `WithdrawPhoneAsync`, so the
.NET tests did not run. The fix returns the database call's `Task<int>` directly.

On [`5d3d86c1`](https://github.com/bezzad/Dalan/actions/runs/50431179899), both builds, the .NET test jobs, the
specs and all 514 client tests passed. Chromium finished with 740 passes (all 30 OAuth cases) and 3 skips.
On the first attempt CON-270 measured the Manage plugins button during a redraw in Persian at 1280 px.
All four CON-270 cases passed on retry on the same commit. The merge did not change CON-270.
No local build or tests.

[ui-test](https://github.com/bezzad/Dalan/actions/runs/50430065098) compared `cc8a2776` to `18f4d0b3` in Chromium
(1440×900 English light, 390×844 English and Persian in both themes, UTC, reduced motion). None of the 34 captures
had horizontal overflow. Only the five Login with Dalan views changed. The radio cards align and mirror in Persian.
The [next comparison](https://github.com/bezzad/Dalan/actions/runs/50431179909) on `5d3d86c1` used the same baseline
and settings. The five form images matched `18f4d0b3`. No overflow in 34 pairs. The other differences were confined
to rounded edges in desktop console search and filters (6 pixels) and the guide's account button (19 pixels).

Step 1: only `scripts/check-rules.sh` was run locally (a grep, not a build): "All 867 rules have tests." The 19 new
placeholder tests are skipped, not passed. `openspec validate m316-oauth-idp --strict`: valid. `pr-checks` on GitHub: see the PR of this change.

Account policy: nothing run on the owner's PC (rule 11). `pr-checks` on GitHub: see the PR of this milestone.

Method policy: nothing run on the owner's PC (rule 11); the result is the `pr-checks` run of its PR (see the PR).

## Known issues (found in the audit)

1. Fixed (AUTH-65): the configured key is the root and never rotates; only ID token keys rotate, so `sub` stays.
2. Fixed (AUTH-69): `prompt=none` with no session returns `login_required` with no screen.
3. Fixed (AUTH-66): wrong or missing client authentication answers 401 `invalid_client`.
4. Fixed (AUTH-68): the TOTP code (`totp`, `otp`) or a recovery code (`otp`) is a proof of the session; a trusted device adds none.
5. Fixed (AUTH-71): a limit per address on each `/oauth/*` door and per client on the token door (429, `Retry-After`).
6. Return addresses are a prefix match for sites (by design, AUTH-40); apps use exact match (AUTH-56).
7. `http://localhost` with any path is allowed for every site client in production (AUTH-40, for builders' tests).

## Branch / commit

Apps (AUTH-56): branch `m316-auth56-apps` from `d1c11e75`, merged as `8bfab7e4` ([PR 647](https://github.com/bezzad/Dalan/pull/647)).

Dashboard rules on `oauth-admin-ui` from `cc8a2776` merged into main as [`48bdd186`](https://github.com/bezzad/Dalan/commit/48bdd186196ad3bc98b0fcc9c014991e34026b45).
The [site changelog](https://dalanet.ir/changelog.json) lists PR 639 in `v1.364.0`. The deployed app page imports
`oauthCard.js`, which calls `setLoginRules`. The public client includes the rules endpoint and both translations.

Claims and tokens: branch `m316-oauth-tokens` from main `1b22061c`, PR to main.

Step 1: branch `spec/oauth-idp-audit` from main `b92384b9`, PR to main (see git log for its merge).
Account policy: branch `m-oauth-account-policy` from main `0fb8bf97`, PR to main.
Method policy: branch `m316-auth-policy` from main `ab6fb56b`, PR to main.

## Exact next action

Levelwise 5.1 remains open. See the dated 20-part report below and [field notes](levelwise-integration-report.md).
Recover the independent commits, open the two PRs, verify the final public guide, then resume at developer registration in a clean staging session.
Keep the showcase empty and m316 open until real browser evidence and the feedback loop are complete.

## Decisions and rationale (log)

| Date | Decision | Why |
|---|---|---|
| 2026-12-18 | Separate "apps" from site clients | third parties live on their own hosts |
| 2026-12-18 | Old clients = ANY + ANY | keeps today's behavior exactly |
| 2026-12-18 | Only real proofs count; proof log per session | no fake evidence in `amr`/`auth_time` |
| 2026-12-18 | Contradiction = method off or unknown value | the two policies only add up; no pair is logically impossible |
| 2026-12-18 | Claim `https://dalanet.ir/policy`, acr under `https://dalanet.ir/acr/` | Dalan's real issuer domain, collision-resistant |
| 2026-12-18 | Phone with `phone` scope + app switch + user tick | the owner's claim contract; rule 5 is about bots |
| 2026-12-18 | Opaque access token kept | owner's instruction |
| 2026-12-18 | Separate `sub` key | key rotation must not change users' ids |
| 2026-12-18 | Skipped placeholder tests per new rule | DEL-02 needs a test per ID; skipped is never "passed" |
| 2026-12-18 | Account policy refused on Dalan's page (403 `<policy>_required`), not sent back to the site | AUTH-60 will turn it into the missing-step flow; until then the person sees what to verify |
| 2026-12-18 | A contact with no proof time counts as unverified | fail closed; AUTH-48 says verified only with Dalan's proof |
| 2026-12-18 | Token re-checks the current policy and account | a stronger policy or a removed contact between code and token must stop the tokens |
| 2026-12-18 | Account policy now asks the missing step instead of 403 | AUTH-60 replaced the temporary refusal |
| 2026-12-18 | Only `email`/`sms` proofs count for the method policy; `dev` proves nothing | no fake evidence |
| 2026-12-18 | `mfa` only for a second-factor code plus another proof, or password plus a code | RFC 8176: two kinds of factor really used |
| 2026-12-18 | One request row keyed by client, return, state, challenge | the page re-posts the same query, so a login in between keeps it |
| 2026-12-18 | prompt=login answers 403 `login_again` | a 401 makes the page refresh the session and retry, a loop |
| 2026-12-18 | No-merge flag on the existing add-contact doors | reuse their code checks and limits; merge stays AUTH-31..34 |
| 2026-12-18 | Refresh family = the code (`code_hash`) | one key for code reuse, replay and revoke; no extra id |
| 2026-12-18 | Refresh family life is absolute from the login | "a fixed expiry"; a stolen family cannot live forever |
| 2026-12-18 | Wider scope on refresh: `invalid_scope`, token not spent | a client mistake should not log the person out |
| 2026-12-18 | Revoke of another client's token: 200, nothing changes | RFC 7009 2.2 answers 200 for invalid tokens; tells nothing |
| 2026-12-18 | `email_verified` from the proof time, not a fixed true | AUTH-48; fail closed for old unproven rows |
| 2026-12-18 | Policy claim requirements read now, `authentication_satisfied` from the login | userinfo must show today's account and client |
| 2026-12-18 | Phone switch as an owner API now, dashboard later (CLI-190) | the claim contract needs it; the UI milestone owns the screen |
| 2026-12-18 | Root key never rotates; only ID token keys do | keeps `sub` and session tokens without a new secret or migration of ids |
| 2026-12-18 | Rotated keys sealed in the database (AES-GCM, key from the root) | a database copy alone cannot sign; one place, no extra files |
| 2026-12-18 | Rotation on the next call, not a background job | one process; nothing to schedule; tests move the clock |
| 2026-12-18 | ES256 (P-256) kept, not P-384 | the OIDC default every library supports; changing it would break clients |
| 2026-12-18 | Logout return address = the client's return addresses | site clients have no registered list; apps (AUTH-56) get exact ones |
| 2026-12-18 | A hint of another person ends nothing | a page of one app must not log out someone else in a shared browser |
| 2026-12-19 | Dashboard rules only for site clients now | owner: only features with a real backend; apps wait for AUTH-56 |
| 2026-12-19 | The client list carries the server's methods | the page must refuse an impossible rule before a save, with the same table as the server |
| 2026-12-19 | Use seconds when a saved proof age is not a whole minute | editing another field must never extend a proof |
| 2026-12-19 | Save the whole form in one transaction | a provider going offline must not leave half the rules changed |
| 2026-12-18 | Wrong client auth on `/oauth/token` stays 400 `invalid_grant` for now | AUTH-66 changes it with its tests in "provider core"; revoke is 401 from the start |
| 2026-12-19 | Apps in `oauth_clients` with a `kind`, not a new table | codes, tokens, consents and policies already key on `client_id`; no second path |
| 2026-12-19 | Public app sending a secret is refused | a wrong setup shows at once; RFC 6749 lets the server refuse it |
| 2026-12-19 | Logo bytes in the database, served by Dalan | rule 7: the consent page loads nothing from another host |
| 2026-12-19 | `openid` always allowed for an app | an app without it could log nobody in |

## گزارش یکپارچه‌سازی Levelwise در ۱۹ دسامبر ۲۰۲۶

**وضعیت فاز ۵٫۱ باز است.** کد توسعه و اصلاح راهنما در commitهای محلی آماده‌اند. هنوز کلاینت واقعی ثبت نشده، PR این تغییرات باز نشده و مدرکی از ورود موفق واقعی وجود ندارد. این بخش وضعیت آخر را مشخص می‌کند. سوابق بالاتر مربوط به مراحل قبلی ارائه‌دهنده است.

### ۱. معماری

Levelwise یک سایت استاتیک Astro است. در شاخهٔ develop، PocketBase فایل‌ها و API را با یک نشانی ارائه می‌کند. مرورگر با SDK رسمی به PocketBase متصل می‌شود. ورود از طریق رمز، گوگل و گیت‌هاب انجام می‌شود. صفحهٔ ورود ثبت‌نام با رمز و بازیابی حساب را هم دارد. مسیرهای عادی به `users` و نشست `authStore` متکی‌اند. نقش، شرکت، گروه، دعوت، دادهٔ آموزشی و توکن‌های شخصی به حساب محلی وابسته‌اند. ایمیل در دعوت گروه، اعلان و بازیابی حساب کاربرد دارد.

یک فرایند Node فقط روی loopback سرور برای OIDC اضافه شده است. سایت با دو مسیر جدید خود Levelwise در PocketBase کار می‌کند. PocketBase پیام‌های کوتاه‌عمر و امضاشده را با فرایند Node مبادله می‌کند. سمت دالان فقط قرارداد عمومی مصرف می‌شود. هیچ تغییر ویژهٔ ارائه‌دهنده برای این برنامه وجود ندارد.

### ۲. OAuth و OIDC پیاده‌شده

۱. ارسال درخواست شروع از صفحهٔ ورود یا تنظیمات. در حالت پیوند، نشست فعلی لازم است. شناسهٔ کاربر از مرورگر پذیرفته نمی‌شود.
۲. دریافت discovery با issuer تنظیم‌شده و بررسی مبدا HTTPS، روش Basic، ES256، S256 و پشتیبانی از `iss` در پاسخ. ساخت مقادیر تصادفی state، nonce، verifier و یک مقدار محرمانهٔ مخصوص همان تب.
۳. انتقال تمام‌صفحه به آدرس مجوز. ورود با کد و PKCE از نوع S256 انجام می‌شود. برای پیوند از `prompt=login` استفاده می‌شود.
۴. بازگشت روی `/dalan/`، حذف query از تاریخچه و ارسال پاسخ از طریق POST. تطبیق حالت، مهلت ده‌دقیقه‌ای محلی، تب، نشست، issuer و یکتایی پارامترها قبل از تبادل. رد رضایت و لغو هر دو می‌توانند `access_denied` باشند.
۵. تبادل یک‌بارهٔ کد با `client_secret_basic` از سرور، همان callback و verifier. بررسی توکن با `jose` و کلیدهای منتشرشده. ذخیرهٔ پیوند محلی در تراکنش و صدور پاسخ معمول احراز هویت PocketBase.
۶. مسیر بازگشت محدود به همان سایت است. خروج، نشست محلی و داده‌های شخصی مرورگر را با مسیر قبلی پاک می‌کند. خروج از دالان درخواست نمی‌شود. access token ذخیره نمی‌شود و دسترسی آفلاین درخواست نشده است.

### ۳. مهاجرت‌ها

مهاجرت جدید Levelwise، `server/pb_migrations/1791301400_dalan_identities.js`، مجموعه‌ای خصوصی با ستون‌های issuer، subject و owner می‌سازد. محدودیت یکتا روی `(issuer, subject)` و `(issuer, owner)` برقرار است. با حذف کاربر پیوند او حذف می‌شود. کلاینت عادی اجازهٔ خواندن یا نوشتن مستقیم این مجموعه را ندارد. مهاجرت کاربران قدیمی را تغییر نمی‌دهد. اجرای واقعی بالا و پایین مهاجرت هنوز بررسی نشده است.

سمت دالان برای این مرحله مهاجرتی اضافه نشد. سوابق مهاجرت سیاست حساب، روش، توکن‌ها، کلیدها و برنامه‌های مستقل در بخش Migrations بالای سند حفظ شده است.

### ۴. ماتریس سیاست

جدول زیر نتیجهٔ مورد انتظار قرارداد عمومی است. به‌ترتیب، «هیچ» و «تأییدنشده» شامل تماس غایب و تماسی است که کاربر هنوز اثبات نکرده است. ستون‌ها وضعیت تلفن را نشان می‌دهند. هر خانه همهٔ سیاست‌های حسابی را که همین حالا برقرارند فهرست می‌کند.

| ایمیل / تلفن | هیچ | تأییدنشده | تأییدشده |
|---|---|---|---|
| هیچ | آزاد | آزاد | آزاد، تلفن، یکی |
| تأییدنشده | آزاد | آزاد | آزاد، تلفن، یکی |
| تأییدشده | آزاد، ایمیل، یکی | آزاد، ایمیل، یکی | آزاد، ایمیل، تلفن، یکی، هر دو |

آزاد معادل `ANY_DALAN_ACCOUNT`، ایمیل معادل `VERIFIED_EMAIL`، تلفن معادل `VERIFIED_PHONE`، یکی معادل `VERIFIED_EMAIL_OR_PHONE` و هر دو معادل `VERIFIED_EMAIL_AND_PHONE` است.

| سیاست روش | شرط اضافه |
|---|---|
| ANY_SUPPORTED_METHOD | یکی از روش‌های پشتیبانی‌شده |
| EMAIL_AUTHENTICATION | اثبات تازه با ایمیل |
| PHONE_AUTHENTICATION | اثبات تازه با پیامک |
| EMAIL_OR_PHONE_AUTHENTICATION | یکی از دو اثبات تازه |
| BOTH_EMAIL_AND_PHONE_AUTHENTICATION | هر دو اثبات تازه |

انتخاب Levelwise، `VERIFIED_EMAIL` همراه `ANY_SUPPORTED_METHOD` است. ایمیل برای دعوت‌ها، بازیابی و شناسایی برخورد با حساب محلی لازم است. نیازی به شماره، روش پیامکی، اثبات دوبارهٔ ایمیل در هر ورود یا دریافت پروفایل نیست. این ماتریس در جلسهٔ حاضر روی حساب‌های واقعی اجرا نشد.

### ۵. قرارداد claim

| داده | تصمیم Levelwise |
|---|---|
| `iss`, `sub` | بعد از اعتبارسنجی، تنها کلید هویت خارجی هستند. تغییر ایمیل پیوند را عوض نمی‌کند. |
| `aud`, `azp` | مخاطب باید همان شناسهٔ کلاینت باشد. مخاطب چندگانه پذیرفته نمی‌شود. در صورت وجود، azp نیز باید مطابق باشد. |
| `exp`, `iat`, `nonce` | اجباری‌اند. امضا با ES256 و کلید شناخته‌شدهٔ JWKS بررسی می‌شود. توکن منقضی یا قدیمی و nonce متفاوت پذیرفته نمی‌شوند. |
| `email`, `email_verified` | آدرس با رضایت و مقدار بولی true لازم است. نبود claim یا رشتهٔ «true» کافی نیست. |
| `https://dalanet.ir/policy` | در فضای نام issuer، دو requirement و دو satisfied بررسی می‌شوند. شواهد تأیید ایمیل نیز لازم است. |
| `auth_time`, `acr`, `amr` | از الگوی عمومی روش ورود پیروی می‌کنند. از آن‌ها نقش یا تأیید تماس استنباط نمی‌شود. |
| تلفن و نام | درخواست و ذخیره نمی‌شوند. |

### ۶. داشبورد

[برنامه‌های من](https://dalanet.ir/dashboard/apps) با HTTP ۲۰۰ و پوستهٔ اولیه پاسخ داد. دسترسی به فرم پس از احراز هویت تأیید نشد. طرح ثبت در محیط توسعه چنین است.

| فیلد | مقدار برنامه‌ریزی‌شده |
|---|---|
| نام و توضیح | Levelwise Dev / Learning roadmaps and team interviews |
| نشان | `public/icon-192.png` از خود Levelwise |
| نوع | confidential، تبادل روی سرور |
| callback دقیق | `http://127.0.0.1:4321/dalan/` |
| staging موبایل | میزبان HTTPS مجاز با همان مسیر، پس از تخصیص دامنه و ثبت جدا |
| دسترسی‌ها | `openid email`، اشتراک تلفن خاموش |
| خروج | محلی، بدون callback خروج سراسری |

هیچ برنامه، کلید یا رمز واقعی ایجاد نشده است. از نشست مالک و میانبر مدیر استفاده نشد.

### ۷. آدرس مستندات

[راهنمای عمومی](https://dalanet.ir/guide/login)، [شروع سریع](https://dalanet.ir/guide/login#quick-start)، [ثبت](https://dalanet.ir/guide/login#create-app)، [آدرس برگشت](https://dalanet.ir/guide/login#callback-urls)، [PKCE](https://dalanet.ir/guide/login#code-pkce)، [سیاست‌ها](https://dalanet.ir/guide/login#policies)، [رضایت](https://dalanet.ir/guide/login#consent)، [claimها](https://dalanet.ir/guide/login#claims)، [اعتبارسنجی کلیدها](https://dalanet.ir/guide/login#jwks)، [امنیت](https://dalanet.ir/guide/login#security)، [خطاها](https://dalanet.ir/guide/login#errors)، [متن ماشین‌خوان](https://dalanet.ir/llms.txt)، [Discovery](https://dalanet.ir/.well-known/openid-configuration) و [JWKS](https://dalanet.ir/oauth/jwks).

کتابخانه‌های سمت برنامه از [اعتبارسنجی jose](https://github.com/panva/jose/blob/main/docs/jwt/verify/functions/jwtVerify.md) و [پاسخ استاندارد PocketBase](https://pocketbase.io/jsvm/functions/_apis.recordAuthResponse.html) استفاده می‌کنند.

### ۸. مثال‌ها

[مثال‌های عمومی](https://dalanet.ir/guide/login#examples) و [بستهٔ فایل‌ها](https://dalanet.ir/examples/sign-in-with-dalan.json) شامل TypeScript برای Node، ASP.NET Core، مرورگر با دو فایل و cURL هستند. پس از به‌روز شدن پاسخ عمومی، پنج فایل دریافت و نمونهٔ سرور با جریان انتخابی مقایسه شد. اجرا با کلاینت واقعی انجام نشد.

نمونهٔ پیکربندی غیرمحرمانهٔ Levelwise در `server/dalan/README.md` است. سایت فقط به `PUBLIC_POCKETBASE_URL` و `PUBLIC_DALAN_LOGIN=true` نیاز دارد. رمز و کلید ارتباط داخلی نباید پیشوند PUBLIC داشته باشند.

### ۹. نتایج تست

| بررسی | نتیجهٔ همین جلسه |
|---|---|
| discovery و JWKS عمومی | دریافت شدند. بررسی metadata و وارد کردن یک کلید عمومی با کتابخانه موفق بود. هیچ ID token واقعی بررسی نشد. |
| `node server/dalan/login.test.mjs` | نه تست سبک پاس شدند. پس از اعمال patch روی پایهٔ تمیز و نصب مجدد وابستگی از کش هم نه تست پاس شدند. |
| بررسی سه صفحهٔ Astro | ورود، تنظیمات و callback بدون خطای نحوی تبدیل شدند. build کامل اجرا نشد. |
| کنترل‌های شبیه‌سازی‌شدهٔ مرورگر | چهار حالت ورود و پیوند فارسی و انگلیسی و محدودیت بازگشت محلی پاس شدند. مرورگر واقعی در این بررسی دخیل نبود. |
| PocketBase و Playwright | تست نوشته شد. اجرا نشد. |
| تست جدید CLI-191 و شواهد UI دالان | تست اضافه شد. CI و بررسی تصویری این تغییرات اجرا نشدند. |

### ۱۰. یافته‌های امنیتی

از روی ایمیل یا تلفن، حساب موجود به‌صورت خودکار پیوند نمی‌خورد. برای پیوند تازه باید کاربر محلی وارد شده باشد، از تنظیمات اقدام کند، با دالان دوباره احراز هویت کند و همان ایمیل تأییدشده را به اشتراک بگذارد. پیوند متعلق به فرد دیگر قابل انتقال نیست. نقش‌ها و وضعیت تأیید کاربر قدیمی عوض نمی‌شوند. در ایجاد کاربر، رمز تصادفی PocketBase انتخاب می‌شود و مقدار تأیید از پاسخ اعتبارسنجی‌شده می‌آید.

ریسک‌های عملیاتی باقی‌مانده شامل ثبت query در لایهٔ میزبانی، دسترسی اسکریپت هم‌مبدأ به نشست عادی SDK، تعویض کلیدهای حقیقی، تنظیم محدودیت درخواست و اجرای هم‌زمان روی PocketBase واقعی است. ثبت query و بدنهٔ پیام‌های احراز هویت باید پیش از staging خاموش باشد. از توکن‌ها و کدها برای گزارش یا تصویر استفاده نمی‌شود.

### ۱۱. سازگاری عقب

هنگام بازبینی نهایی، شاخهٔ develop در `2eb8833a` یک پیاده‌سازی هم‌زمان را دریافت کرده بود. در آن نسخه، `server/pb_hooks/dalan.pb.js` برای دریافت هویت از UserInfo استفاده می‌کند. بررسی امضای ID token و پیوند صریح در این hook انجام نمی‌شود. به همین دلیل تغییر جدید بر پایهٔ آخرین develop آماده شد. وقتی پرچم جدید خاموش است، دکمهٔ اصلی oidc و hook قبلی دست‌نخورده‌اند. در آزمایش جدید، حضور ارائه‌دهندهٔ فعال oidc باعث توقف مسیر جدید می‌شود تا دو شیوهٔ نگاشت با هم اجرا نشوند. برای انتقال کاربران قبلی در آینده باید مالکیت هر دو حساب اثبات شود. انتقال نشست یا کاربران محیط اصلی در این کار انجام نشد.

بدون فعال‌سازی صریح، دکمه‌های جدید نمایش داده نمی‌شوند. مسیرهای رمز، بازیابی، گوگل، گیت‌هاب، Turnstile، توکن‌های شخصی و دسترسی گروه‌ها حفظ شده‌اند. نشست تازه از پاسخ عادی PocketBase استفاده می‌کند. مسیر قبلی خروج پاک‌سازی دادهٔ تب را هم انجام می‌دهد. محدودیت مقصد بازگشت برای ورودهای قبلی نیز اعمال می‌شود. سازگاری کامل هنوز به CI و تکرار ورودهای واقعی نیاز دارد.

### ۱۲. تغییرات Levelwise

- `server/dalan/` شامل سرویس اعتبارسنجی، وابستگی قفل‌شدهٔ jose، راهنما و تست‌هاست.
- `server/pb_hooks/dalan.js` و `dalanLogin.pb.js` دو مسیر POST در `/api/levelwise/dalan/start` و `/api/levelwise/dalan/finish` و تراکنش نگاشت را تعریف می‌کنند.
- `src/scripts/dalan.ts`، `src/pages/dalan/index.astro`، صفحه‌های ورود و تنظیمات، `sync.ts` و متن‌های `ui.ts` تغییر کردند. از دکمه، فرم، پیام وضعیت، جهت و تم موجود استفاده شد.
- گردش کار Check برای تست‌های شبیه‌سازی و PocketBase موقت آماده شد. هیچ استقرار تولیدی افزوده نشد.

### ۱۳. نتایج سرتاسری

| سناریو | شواهد تکمیلی | دالان واقعی در دسکتاپ و موبایل |
|---|---|---|
| ثبت‌نام اول، consent، بازگشت، صدور نشست | منطق نگاشت تست شد. مسیر مرورگر نوشته شد. | اجرا نشد |
| خروج و ورود مجدد با همان شناسه | یکتایی با تست سطح تابع بررسی شد. | اجرا نشد |
| کاربر قبلی و پیوند صریح | برخورد ایمیل، حفظ نقش و جلوگیری از انتقال پیوند تست شد. | اجرا نشد |
| تماس تأییدنشده، اجازه ندادن به ایمیل، claim غایب | عدم پذیرش دادهٔ ناقص تست شد. مرحلهٔ اثبات واقعی باز است. | اجرا نشد |
| رد رضایت یا لغو | پاسخ شبیه‌سازی‌شدهٔ access_denied تست شد. | اجرا نشد |
| انقضا، کد یا پاسخ تکراری، نشست متفاوت | انقضای محلی، پاسخ مبهم و تبادل هم‌زمان شبیه‌سازی شد. | اجرا نشد |
| توکن نامعتبر، امضا و مخاطب نادرست | داده و کلید آزمایشی در تست محلی بررسی شد. | اجرا نشد |
| ثبت تکراری هم‌زمان و ورودهای قبلی | دو قید یکتا تعریف شدند. آزمون واقعی دیتابیس و سایر ارائه‌دهنده‌ها باز است. | اجرا نشد |

برای CI عرض‌های ۳۹۰ و ۱۲۸۰، فارسی RTL و انگلیسی LTR، تم روشن و تیره پیش‌بینی شده‌اند. نتیجهٔ CI با شواهد واقعی ارائه‌دهنده جدا ثبت خواهد شد.

### ۱۴. مشکلات مستندات

اولین درخواست مثال‌ها ۴۰۴ بود و متن عمومی قدیمی با discovery دربارهٔ refresh اختلاف داشت. در تکرار نهایی مثال‌ها ۲۰۰ شدند و متن جدید منطبق بود. راه‌های ثبت برنامه از داشبورد، کنترل صادرکننده در شروع سریع و رفتار برخورد با حساب محلی به توضیح بیشتر نیاز داشتند. جزئیات هر مانع، علت معلوم یا نامعلوم و تکرار آن در [گزارش تجربه](levelwise-integration-report.md) ثبت شده است.

### ۱۵. بهبودهای دالان

راهنمای هر دو زبان و متن ماشین‌خوان برای برنامه‌های مستقل تکمیل شدند. نمونهٔ بازگشت `iss` را نشان می‌دهد و شروع سریع پاسخ مبهم و خطا را از کد موفق جدا می‌کند. بخش امنیت پیوند صریح و کلید مرکب را توضیح می‌دهد. تست محتوای CLI-191 اضافه شد. تغییر ظاهری، استثنای نام برنامه یا تغییر پروتکل انجام نشد. باگ اجرایی سمت ارائه‌دهنده با حساب واقعی بازتولید نشد.

### ۱۶. تصویر و showcase

هیچ تصویر واقعی از ورود موفق ثبت نشده است. تا تکمیل سفر واقعی، مدخلی حتی به‌عنوان نمونهٔ موفق در «Built with Dalan» ساخته نمی‌شود. بعد از موفقیت، فقط پیش‌نویس منتشرنشده با شرح کاربرد، سیاست، مسیر ورود، لینک راهنما و تصاویر پاک‌سازی‌شده تهیه شود. نشانی callback، اطلاعات شخصی، شناسهٔ کاربر، OTP و توکن در تصویر نباشند. موفقیت staging مجوز ادعای دسترسی تولیدی نیست.

### ۱۷. محدودیت‌ها

کپی‌های Git مستقل و محیط توسعهٔ مجزا استفاده شدند. حساب توسعه‌دهندهٔ مجاز در محیط مجزا، کلاینت ثبت‌شده، حساب کاربر تست و مسیر دریافت کد وجود نداشتند. روشن نیست در ورود واقعی OTP لازم شود. اجرای محلی سرور به علت محدودیت پورت و مرورگر به علت نبود تأیید اجرای خارج از محیط محدود ممکن نشد. نوشتن مستقیم در git اصلی، ارسال شاخه و تأیید تعاملی GitHub در این جلسه فراهم نبود. سرویس دالان ری‌استارت نشد.

### ۱۸. استقرار و بازگشت

برای ادامه، یک PocketBase آزمایشی خالی، یک فرایند Node روی loopback و یک سایت staging با callback دقیق آماده شود. کلید داخلی تصادفی مستقل بین Node و PocketBase مشترک است. secret کلاینت فقط به Node داده می‌شود. با توقف Node درخواست‌های باز از بین می‌روند. راه‌اندازی مجدد با محیط تمیز در راهنمای Levelwise آمده است.

برای غیرفعال کردن، پرچم سایت را حذف و خروجی استاتیک را تازه کنید، کلید ارتباط را از PocketBase بردارید و سرویس اعتبارسنجی را متوقف کنید. نگاشت‌ها و کلاینت را برای بازیابی نگه دارید. حذف مجموعه با migration معکوس پیوندها را از بین می‌برد. پیش از چنین کاری مسیر بازیابی حساب‌های وابسته و نسخهٔ پشتیبان بررسی شود. هیچ استقرار یا rollback واقعی انجام نشده است.

### ۱۹. شاخه‌ها، commit و PR

| مخزن | مبنا | تغییر محلی و شاخهٔ پیشنهادی |
|---|---|---|
| Levelwise | `develop` در `2eb8833a` | `4629c3a0` در بستهٔ Levelwise، مقصد پیشنهادی `feat/dalan-sign-in-dev` |
| Dalan | `63b029a8` | `72b78c95` برای راهنما و commit بعدی گزارش‌ها در HEAD بستهٔ Dalan، مقصد پیشنهادی `docs/levelwise-login-feedback` |

هیچ‌یک از این دو تغییر جدید push یا ادغام نشده است. بسته‌ها روی پایه‌های ذکرشده قابل بازیابی‌اند. PR قبلی راهنمای عمومی پیش از تغییرات این گزارش ادغام شد. وضعیت سبز آن فقط برای همان نسخه است.

[MR 656](https://github.com/bezzad/Dalan/pull/656)

بررسی‌های PR جدید دالان باید خودکار اجرا شوند. پیش از ادغام، شواهد UI، تست‌های طراحی و Result همان commit بررسی شوند. تنها مسیر مجاز ادغام دالان `scripts/pr-merge.sh` است. مقصد تغییر Levelwise شاخهٔ develop است. خروجی اصلی سایت و استقرار نباید فعال شوند.

### ۲۰. ادامهٔ Levelwise و برنامهٔ بعدی

۱. شاخه‌ها را از بسته‌ها در محیط دارای دسترسی بازیابی و PRها را باز کنید. راهنمای نهایی ثبت مستقل را از صفحهٔ عمومی دوباره باز کنید.
۲. با حساب مجاز یک کلاینت جدا برای محیط توسعه بسازید. callback و حداقل scope را بر اساس استفادهٔ واقعی انتخاب کنید و secret را در محل امن قرار دهید.
۳. discovery را از issuer مورد اعتماد دریافت کنید. جریان PKCE، بازگشت امن، پذیرش claim و پیوند صریح را با دادهٔ آزمایشی بررسی کنید.
۴. با پیکربندی تمیز، برای کاربر جدید و قدیمی روی موبایل و دسکتاپ ورود، تأیید لازم، رضایت، خروج و بازگشت را تکرار کنید. شناسه‌ها را خصوصی مقایسه و تنها نتیجهٔ برابری را ثبت کنید.
۵. هر مانع را همراه علت و تکرار مستند کنید. بهبود عمومی را در دالان انجام دهید و مرحله را از دستور عمومی اصلاح‌شده تکرار کنید. سپس پیش‌نویس غیرعمومی showcase و شواهد واقعی را آماده کنید.
