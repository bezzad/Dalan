# m108: a signed release manifest for the agent (console prerequisite 1.7)

## Why
Decision 7 of m100: the agent updates itself and checks our own signature, with no code-signing certificate. The owner
made the key pair on 2026-12-02: the private key is the repository secret `AGENT_SIGNING_KEY`; the public key goes into
the agent.

## What changes
- DEL-11 (from m100, now with its test): `scripts/sign-agent.sh <folder> <version>` writes `manifest.json`
  (`{"version", "files": {name: sha256}}`) and `manifest.sig` (DER ECDSA P-256 over SHA-256, `openssl dgst`). The
  release run calls it before the deploy, in its own step with the secret; no secret, no release.
- The agent: `ReleaseManifest` with the public key, `Verify` (signature) and `Matches` (a file's hash). The update
  (m100 task 2.2) uses it; nothing calls it yet.
- `deploy/pull-deploy.sh`: when the running release has `agent/manifest.json`, its agent files all stay as they are, so
  the server's own Linux build never breaks a signed set. Agent files change only by a release run (DEL-10).
- No new setting. docs/SERVER.md lists the secret.
