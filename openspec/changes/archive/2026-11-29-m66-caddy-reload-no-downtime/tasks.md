# Tasks

Owner asked 2026-11-29 (thread "Find cause of self-signed certificate errors"). After m65.

- [x] 1. Spec: OPS-18 changed (reload, not restart)
- [x] 2. Tests: wildcard_cert_test (reload once), caddy_test (a real reload: the same Caddy serves the new certificate, no refused request)
- [x] 3. Caddyfile admin socket, caddy.service RuntimeDirectory and ExecReload, wildcard-cert.sh reload
- [x] 4. Docs: ARCHITECTURE decision, SERVER.md
- [x] 5. CI green, final review, merge (#176), archive. The server takes it on the next `install.sh` run (setup.sh installs the Caddyfile, the unit and the hook)
