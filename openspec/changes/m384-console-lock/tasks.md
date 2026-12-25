## 1. Tests first

- [ ] 1.1 A program of the same user with no proof, and a request with no passkey time, against the built agent (CON-85, CON-467)
- [ ] 1.2 A listener on `[::1]` where `localhost` is `::1` first (AGT-37)
- [ ] 1.3 The server's half: every kind of request carries the time, the one after `passkey off` does not (SITE-37)

## 2. Build

- [ ] 2.1 `Console/Auth.cs`: no Linux exception, the passkey time needed
- [ ] 2.2 `LocalForwarder.cs`: 127.0.0.1 for the console
- [ ] 2.3 docs/CONSOLE.md, docs/ARCHITECTURE.md, the console's checklist
