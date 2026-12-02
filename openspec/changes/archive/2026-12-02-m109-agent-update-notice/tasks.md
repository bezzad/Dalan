## 1. Version
- [x] 1.1 Failing tests: a release builds the agent with its version (DEL-13)
- [x] 1.2 `DALAN_AGENT_VERSION` in the agent smoke test; the release jobs pass `deploy/version.sh`

## 2. Notice
- [x] 2.1 Failing tests: newer manifest gives `update`; same or no manifest gives none; older than the minimum or no version gives 426; the agent sends its version and prints the notice (SITE-43)
- [x] 2.2 `AgentReleases` (manifest version), `AgentVersion` in the agent, the session answer, `Sites:AgentMinVersion`, the agent side

## 3. Gate
- [x] 3.1 m100: SITE-43 out (now here), task 2.1 names m109; settings list
- [x] 3.2 CI green on GitHub; review the whole diff; merge; archive m109
