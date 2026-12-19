# m316: Login with Dalan as a complete, self-service OpenID Connect provider (spec only)

## Why
Login with Dalan (AUTH-40 to AUTH-43, AUTH-55, SITE-26, CLI-97) works for Dalan's own sites: code + PKCE, ES256 ID
tokens, discovery, JWKS, pairwise `sub`, consent. A third-party developer cannot use it alone yet: a client exists only
for a Dalan site, there is no refresh, revocation, logout, `prompt`/`max_age`, `auth_time`/`acr`/`amr`, no way to ask for
a verified email or phone or a fresh SMS proof, and the signing key cannot rotate (the `sub` key comes from it). The
owner wants Dalan to be a production identity provider that a developer integrates from the public docs only, with
Levelwise as the first real app (`docs/implementation/oauth-progress.md` keeps the full requirement and the progress).

This change is step 1 of the project: the audit and the rules. No product code. Every new rule has a skipped test
(`tests/Dalan.Identity.Tests/OAuthIdpPendingTests.cs`) so DEL-02 holds; a later milestone makes each one real and failing
first (rule 9), then builds it.

## What changes
- AUTH-56 (new): apps that are not Dalan sites: random client id, exact registered return addresses, confidential or
  public (PKCE, no secret).
- AUTH-57 (new): account policy per client (five values, truth table, server side, never weakened by the request,
  existing clients keep `ANY_DALAN_ACCOUNT`).
- AUTH-58 (new): authentication method policy per client (five values), fresh proof. AUTH-67 (new): impossible
  settings (unknown value, a method this server turned off) refused on save and at authorize.
- AUTH-59 (new): `prompt`, `max_age`, `acr_values`. AUTH-68 (new): `auth_time`, `acr`, `amr` (RFC 8176 values, Dalan
  extensions listed), only from real proofs.
- AUTH-60 (new): finishing a missing requirement inside the login (scenarios A to D): only the missing step, then back to
  the same authorize request; step-up; never a merge by email or phone. AUTH-69 (new): E cancel, F `prompt=none`, loop
  guard.
- AUTH-61 (new): the claim contract and the `phone` scope. AUTH-70 (new): the `https://dalanet.ir/policy` evidence claim.
- AUTH-62 (new): refresh tokens with rotation and replay detection; refresh checks the policies again, never a fresh login.
- AUTH-63 (new): revocation (RFC 7009) and what a changed, removed or unverified contact, a removed consent, a suspended
  or deleted account do to tokens.
- AUTH-64 (new): RP-initiated logout.
- AUTH-65 (new): signing key rotation; the `sub` key separated from the signing key.
- AUTH-66 (new): protocol hardening: `invalid_client` per RFC 6749, `iss` in the authorization response (RFC 9207),
  codes, CSRF, session fixation. AUTH-71 (new): rate limits, no account enumeration, no secret in a log, audit.
- AUTH-42, AUTH-43 (modified): refresh token and `invalid_client`; the phone only with the `phone` scope and an explicit
  tick (rule 5 is about bots; AUTH-43 said "never the phone" for sites).
- CLI-190 (new): the developer dashboard for apps. CLI-191 (new): the public "Sign in with Dalan" docs (23 sections,
  working examples tested in CI). CLI-192 (new): "Built with Dalan" on the showcase page, from one data file.
- AUTH-72 (new): CORS for browser public apps on the token and revoke doors (origins of their return addresses), and for
  the discovery and the keys, so the documented browser example really works.

## Impact
- Spec: `openspec/changes/m316-oauth-idp/specs/identity/spec.md`, `specs/client/spec.md`.
- Docs: `docs/implementation/oauth-progress.md` (new).
- Tests: `tests/Dalan.Identity.Tests/OAuthIdpPendingTests.cs` (skipped placeholders, one per new rule).
- Later milestones: `src/Identity/Dalan.Identity/OAuth/*`, `Sessions/*` (proof log), migrations, `client/src/authorize.ts`,
  My apps, `/guide/login`, `/llms.txt`, the showcase page.
