# m332: Login with Dalan works the first time (RS256, clear rules, debugging, quick start)

## Why
Levelwise (Astro + PocketBase, a confidential client) was the first real third-party app (m316 task 5.1). It needed many
rounds of debugging: ID tokens were only ES256, which PocketBase's generic OIDC provider and many older libraries cannot
check (Levelwise wrote a separate Node service only for that); the account requirement was silent (Dalan gave a token, the
app refused it because the policy claim was not what it expected, and nothing said why); a failed login could not be
debugged; "Visitors log in with Dalan first" put the whole host, APIs too, behind an HTML login; and the docs had no quick
start. The next developer should connect with any generic OIDC library from the discovery address, the client id, the
secret and one callback URL, with no custom code, and every wrong setting should say what to change.

## What changes
Built in four PRs, one after the other:
1. AUTH-73 (new): RS256 ID tokens, a signing algorithm per client (new clients RS256, existing ones keep ES256), both keys
   in the JWKS. AUTH-74 (new): the callback URLs Dalan really accepts are shown exactly, with the issuer and the discovery
   address, and checked on save.
2. AUTH-75 (new): the app asks for an account requirement at authorize (`dalan_account`); only stronger; when the account
   cannot meet it the answer is a standard OIDC error, never a token the app has to refuse. CLI-193 (new): the dashboard
   shows each requirement's exact claim value and recommends "Verified email" with the `email` scope. SITE-66 (new):
   "Visitors log in with Dalan first" is off by default, explained, and a non-browser request gets a JSON 401.
3. AUTH-76 (new): recent sign-ins per client (time, result, callback URL, scopes, requirements asked; never a token or a
   secret) and a Test login that shows the decoded claims. AUTH-77 (new): clear error pages for an unregistered callback URL
   (with the expected rule), an unknown client, a wrong secret and a missing PKCE.
4. CLI-194 (new): a quick start page with the env block, the callback rules, recommended rules for email login, a 6-step
   test checklist, a symptom table, and ready setups for PocketBase, Auth.js, a plain Node server (openid-client) and Python
   (Authlib).

## Impact
- `src/Identity/Dalan.Identity/OAuth/*`, `src/Sites/Dalan.Sites/Login/*`, Identity migrations (new columns only, nothing
  dropped), `client/src/oauthCard.ts`, `loginApps.ts`, `appPage.ts`, `loginDocs.ts`, `/llms.txt`.
- New setting: `Identity:OAuthSignInLog` (how many recent sign-ins are kept per client, start 50).
