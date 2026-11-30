# m83: set up "Log in with Google" on the live server

## Why
Google login is built and off (m61, AUTH-54). The owner (2026-11-30) will turn it on later and wants it as its own task.
The server setup runs from GitHub now (OPS-21), so the Google client can come from two GitHub secrets, like the others.

## What changes
- OPS-26 (new): the `server-setup` workflow passes the optional secrets `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET`
  to `install.sh`; `setup.sh` writes `Identity__Google__ClientId`, `ClientSecret` and `CallbackUrl` into `dalan.env`.
  Empty secrets keep `dalan.env` as it is.
- docs/SERVER.md: the steps, with the GitHub secrets way first.
- No new setting.
