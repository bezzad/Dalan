## 1. Server
- [x] 1.1 Failing tests: the manifest files download; `update` has `idle_seconds` and `health_seconds` (SITE-44)
- [x] 1.2 `Files` with the manifest; `Sites:AgentUpdateIdleSeconds`, `Sites:AgentUpdateHealthSeconds`

## 2. Agent
- [x] 2.1 Failing tests: a signed release downloads and checks; a wrong signature or file is not kept; the agent exits 75 when idle (AGT-26)
- [x] 2.2 Failing tests: the launcher switches on 75 and keeps a healthy version; it goes back when the new one fails (AGT-30)
- [x] 2.3 `Updater`, `AutoUpdate`, the launcher's switch and health check, `dalan update`

## 3. Gate
- [x] 3.1 m100: AGT-26 and AGT-30 out (now here), task 2.2 names m110 and leaves AGT-27 and AGT-28 for m113
- [ ] 3.2 CI green on GitHub; review the whole diff; merge; archive m110
