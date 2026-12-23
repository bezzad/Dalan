## ADDED Requirements

### Requirement: CLI-190 Developer dashboard for Login with Dalan apps
My apps SHALL let owners manage Login with Dalan. Site clients show their name, type, return hosts and scopes. Apps (AUTH-56) add name, logo, description, type fixed at creation, return and logout addresses, scopes and confirmed deletion. Show the secret once and confirm rotation and disabling. Use radio cards with reasons (AUTH-67), proof age, phone permission, live summary, preview and connection instructions per `docs/UI.md`.

#### Scenario: Manage a site client
- **WHEN** the owner enables Login with Dalan, edits the rules and rotates the secret
- **THEN** the card shows the confidential client id, active return hosts and available scopes, keeps unsaved edits during rotation and never recovers a secret after reload
- **AND** disabling asks first and revokes access

#### Scenario: The preview
- **WHEN** the owner picks a choice
- **THEN** the page shows at once who can log in, the steps a person may be asked for, the ID token claims and the personal data the app gets, at 320px in both languages and themes

#### Scenario: Save a policy
- **WHEN** the owner sets `VERIFIED_EMAIL_AND_PHONE` and `PHONE_AUTHENTICATION`
- **THEN** the page saves it with an `ok` toast and the preview shows that both contacts must be verified and each login needs a recent SMS code

#### Scenario: A wrong return address (apps, AUTH-56)
- **WHEN** the owner adds `http://levelwise.example/cb`
- **THEN** the field shows that only https or a loopback address is allowed, and nothing is saved

#### Scenario: An impossible policy
- **GIVEN** a server with no SMS sender
- **WHEN** the owner picks `PHONE_AUTHENTICATION`
- **THEN** the page shows the reason from AUTH-67 and nothing is saved

### Requirement: CLI-191 Public docs of Sign in with Dalan
`/guide/login` SHALL hold, in both languages, after its short steps, a reference of 23 sections of real, tested behavior, each with an anchor and in a table of contents. Each documented example (TypeScript for Node.js, ASP.NET Core, a browser public client with PKCE, cURL) SHALL be a file in `client/examples/sign-in-with-dalan/` that the page shows as it is and that CI runs against a real Dalan server. `/llms.txt` SHALL hold the same facts in short English.

#### Scenario: Policies explained
- **WHEN** a reader opens the policies section
- **THEN** it has use cases (a public forum, a newsletter, a delivery, email or phone, both, a new phone proof each time), one table of all ten policies with their result and a sample policy claim, and says that a verified contact proves neither a legal identity nor how the person logged in
#### Scenario: Every section is there
- **WHEN** `/guide/login` is drawn in English and in Persian
- **THEN** it has, each with an anchor: What is Sign in with Dalan, Quick start, Create an app, Callback URLs, Client ID and secret, Public and confidential clients, Authorization code with PKCE, Authentication and verification policies, Scopes, Consent and privacy, ID tokens and access tokens, Token claims reference, UserInfo, Refresh tokens, Logout and revocation, Discovery, JWKS and validation, Errors, Security best practices, Troubleshooting, Examples, Migration guide, FAQ

#### Scenario: The examples work
- **WHEN** CI runs each documented example against a test server
- **THEN** the TypeScript, ASP.NET Core and browser examples end with the user's `sub` from an ID token they checked (signature with the JWKS, `iss`, `aud`, `exp`, `nonce`), and the cURL example with the same `sub` from UserInfo

#### Scenario: No secret in the browser
- **WHEN** the browser example is read
- **THEN** it sends only `client_id` and the PKCE verifier, never a secret

### Requirement: CLI-192 Built with Dalan
The showcase page SHALL have a "Built with Dalan" part drawn from one data file (`client/public/built-with-dalan.json`), so a new entry needs no code change. Only sign-in integrations marked `published` SHALL be shown in this part. With none, the part is not drawn. No made-up entry SHALL be in the file. A site preview (CLI-197) is separate. Levelwise SHALL only appear in this part once its real sign-in integration is live.

#### Scenario: What an entry holds
- **WHEN** an entry is written
- **THEN** it has, in both languages, a name, a logo served by Dalan, one line, its address (opens in a new tab, `a.button.out`), its use case, its account and authentication policies, a short note on its use of Sign in with Dalan and a plain button to the docs section it used
#### Scenario: A published entry
- **GIVEN** a published entry for an app
- **WHEN** a visitor opens the showcase
- **THEN** Built with Dalan shows its logo, name, line, use case and policies, its address opening in a new tab and its docs link

#### Scenario: Nothing published
- **GIVEN** the file has only unpublished entries
- **WHEN** a visitor opens the showcase
- **THEN** there is no Built with Dalan part
