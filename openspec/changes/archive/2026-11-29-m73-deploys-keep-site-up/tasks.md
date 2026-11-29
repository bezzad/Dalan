# Tasks

Owner asked 2026-11-29 after dalanet.ir and the whole server froze during a self-build. After m69 (m70 to m72 are open PRs).

- [x] 1. Spec: OPS-22 and OPS-23 new
- [x] 2. Tests: caddy_test (a request waits for a stopped upstream; no traffic while `/ready` says 503), setup_test (unit
      lines), pull_deploy_test (the build gets the no-build-server settings)
- [x] 3. Caddyfile `lb_try_duration`, `lb_try_interval`, `health_uri`, `health_interval`; unit lines; `pull-deploy.sh` exports
- [x] 4. Docs: SERVER.md, ARCHITECTURE decisions log
- [x] 5. CI green, final review, merge (#187), archive. The owner runs `install.sh` once on the server
