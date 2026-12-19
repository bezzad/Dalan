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
`/guide/login` and `/llms.txt` SHALL hold, in both languages, 23 sections about real, tested behavior only, in the order of the scenario below. Each documented example (JavaScript/TypeScript server, ASP.NET Core, a browser public client with PKCE, cURL) SHALL run in CI against a test server and log a user in.

#### Scenario: Every section is there
- **WHEN** `/guide/login` is drawn in English and in Persian
- **THEN** it has, each with an anchor: What is Sign in with Dalan, Quick start, Create an app, Callback URLs, Client ID and secret, Public and confidential clients, Authorization code with PKCE, Policies, Scopes, Consent, ID and access tokens, Claims reference, UserInfo, Refresh tokens, Logout and revocation, Discovery, JWKS validation, Errors, Security, Troubleshooting, Examples, Migration guide, FAQ

#### Scenario: The examples work
- **WHEN** CI runs each documented example against a test server
- **THEN** each one ends with the user's `sub` from a checked ID token

### Requirement: CLI-192 Built with Dalan
The showcase page SHALL have a "Built with Dalan" part that lists apps using Sign in with Dalan: icon, name, one line, a link to the app (`a.button.out`). An entry SHALL be added by its owner from the app's page and shown only after an admin approves it (as CLI-29). The list SHALL grow without a code change. Levelwise is the first entry, once its real integration is live.

#### Scenario: An approved entry
- **GIVEN** an approved entry for Levelwise
- **WHEN** a visitor opens the showcase
- **THEN** Built with Dalan shows Levelwise with its link opening in a new tab
