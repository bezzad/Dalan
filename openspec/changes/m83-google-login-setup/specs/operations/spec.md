## ADDED Requirements

### Requirement: OPS-26 Google login is set up from GitHub secrets
The `server-setup` workflow SHALL pass the optional secrets `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET` to `deploy/install.sh` in its environment, never on a command line. With both set, `setup.sh` SHALL set `Identity__Google__ClientId`, `Identity__Google__ClientSecret` and `Identity__Google__CallbackUrl` (`https://<site>/api/auth/google/callback`) in `dalan.env` and keep every other line. With them empty, `dalan.env` SHALL NOT change.

#### Scenario: Secrets set
- **GIVEN** the GitHub secrets `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET`
- **WHEN** `server-setup` runs
- **THEN** `dalan.env` has the three Google lines and "Log in with Google" shows on the login card
