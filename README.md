# Dalan

Dalan (دالان) — run your bot or web app from a home computer, no public IP and no server. A relay platform hosted in Iran with a Telegram-compatible Bot API, phone-verified users, and site hosting.

**Status:** milestone 6 (rich messages) — a person can open the PWA, log in with an SMS code or a password, start a bot, tap reply and inline buttons, send and get files, and see edits, deletes and the pinned message live. A bot reads by long polling (`GET /v1/updates`) and answers (`POST /v1/messages`), or uses a stock Telegram library with only the server address and token changed (messages, buttons, callbacks, files, edit, delete, pin, commands).

## Quick start

Needs the .NET 11 SDK, Node 26 and Docker (for PostgreSQL on your machine).

```bash
(cd client && npm ci && npm run build && npm test)   # the server embeds the built client
dotnet test -c Release
docker compose up -d
dotnet run --project src/Dalan.Host
```

Try it with the demo bot (a new database gives it id 1):

```bash
docker compose exec postgres psql -U dalan -c "INSERT INTO relay.bots (username, name, owner_user_id, token_hash, created_at) VALUES ('demo', 'Demo bot', 0, sha256('local-demo-secret-not-for-production'), now()) RETURNING id"
node scripts/demo-bot.mjs 1
```

Then open <http://localhost:5000/@demo> in Chrome or Firefox, log in with any Iranian mobile number, and press Start. On your machine no SMS is sent: the login code is written to the server log (`Notification:SmsProvider` is `log`), or use the development login link under the form.

## Start the Agent, a site or a bot at boot

See the [Linux startup guide](docs/LINUX-STARTUP.md#english) · [راهنمای فارسی](docs/LINUX-STARTUP.md#فارسی).

## Run a web app with a passkey

The `dalan` agent shows an app from your computer at `https://<name>.dalans.ir`. A site can be open only to you, with a passkey (Face ID, Touch ID or a device lock; it syncs with iCloud Keychain):

```sh
curl -fsSL https://dalanet.ir/install.sh | sh      # or https://dalans.ir/install.sh (AGT-29)
dalan login <access key>
dalan http 3000 --name mysite
dalan passkey on mysite --fresh /admin   # only you; /admin asks for the passkey again after a few minutes
dalan passkey link mysite                # a one-time link to add a passkey on your phone
dalan passkey list
dalan passkey reset                      # remove every passkey, end every session, print a new link
dalan passkey off mysite
```

Your app gets `X-Dalan-User`, `X-Dalan-Name` and `X-Dalan-Auth-Time`. To prove a request came through your own agent, add `"headers": {"X-App-Key": "@~/.config/myapp/key"}` to the site in `~/.config/dalan/dalan.json`: the agent adds it on your computer, and the value never leaves it. Behind a firewall that blocks Dalan: `"proxy": "socks5://host:port"` in the same file.

Add the passkey on each device once, with no terminal: open the site on that device and log in to Dalan when it asks; then the site offers "Add a passkey for this device". Next time the passkey window opens by itself, with no tap. Only the owner, with a Dalan login of the last few minutes, gets through; the system window saves the passkey (iCloud Keychain on iPhone and Mac, Google on Android), and every new passkey sends you a notice. "Add a passkey on this device" in My apps does the same.

A bot of yours can also send you the link (Bot API method `sendPasskeyLink`). The MCP server and `dalan.mjs` manage bots only; sites and passkeys are in the `dalan` agent and the HTTP API. Full guide: <https://dalanet.ir/llms.txt> (section "Only the owner, with a passkey") and <https://dalanet.ir/guide/login>.

## Docs

- [Design](docs/DESIGN.md) — what and why
- [Architecture](docs/ARCHITECTURE.md) — how the code is shaped
- [Testing](docs/TESTING.md) — how rules are tested
- [Specs](openspec/specs) — current rules
- [CLAUDE.md](CLAUDE.md) — commands, layout and rules for contributors and AI agents
