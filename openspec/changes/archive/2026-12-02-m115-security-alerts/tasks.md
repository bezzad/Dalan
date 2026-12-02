## 1. Server
- [x] 1.1 Failing tests: a password change, the second factor on and off, and a new device send an alert; a normal login does not; no push means an email; the revoke link ends every session once (NTF-15 to NTF-17)
- [x] 1.2 `ISecurityAlerts`; `identity.revoke_links` and `identity.known_devices`; the device cookie; `POST /api/auth/revoke`
- [x] 1.3 Failing test, then `POST /api/agent/alerts` with its daily limit (NTF-15 to NTF-17)

## 2. Client
- [x] 2.1 Failing test, then the `/revoke` page (CLI-160)

## 3. Gate
- [x] 3.1 m100: NTF-15 out (now NTF-15 to NTF-18 here), task 2.5 names m115
- [ ] 3.2 CI green on GitHub; review the whole diff; merge; archive m115
