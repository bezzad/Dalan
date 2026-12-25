## 1. Tests first

- [ ] 1.1 Browser tests against a gate that ends the sign-in: idle, a message, a command, back from the background, typed text, files, a dropped stream, Settings, a thread's pane, a slow line (CON-474, CON-475, CON-466)
- [ ] 1.2 Guards: no network, 5xx, the console's own cookie, no Dalan, a cancelled passkey (CON-474, CON-476)
- [ ] 1.3 The session of 24 hours (SITE-32)

## 2. Build

- [ ] 2.1 `Sites:PasskeyLoginHours` 24
- [ ] 2.2 One way out and back in `net.js`; the box and the chat in `chat.js` and `app.js`
- [ ] 2.3 docs/DESIGN.md, docs/CONSOLE.md, docs/CONSOLE-UI.md
