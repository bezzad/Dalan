# Dalan — Iran server runbook

How to set up the production server, deploy, back up and run the shutdown drill. Rules: `OPS-09` to `OPS-18`, `DEL-04` to `DEL-08`. Facts behind it: `docs/DESIGN.md` section 14.

## 1. Before the server

1. Server in an Iranian data centre (ours: ArvanCloud cloud server, since 2026-11-29), newest Ubuntu LTS, 2 vCPU or more, 4 GB RAM or more (8 GB is safer: the server builds main itself), 50 GB or more SSD, one public IPv4. In the provider's firewall (Arvan: security group) open only TCP 22, 80, 443 inbound; outbound stays open.
2. Log in with your own SSH key instead of a password (on your own machine; skip `ssh-keygen` if `~/.ssh/id_ed25519.pub` exists):

   ```bash
   ssh-keygen -t ed25519
   ssh-copy-id -i ~/.ssh/id_ed25519.pub root@<server>
   ssh root@<server>     # must not ask for a password
   ```

3. Check the server (on the server). Ports 80 and 443 must be free; stop any old web server first:

   ```bash
   lsb_release -ds; free -m; df -h /; ss -ltnp | grep -E ':(80|443|5432|5000) '
   ```

4. DNS hosted inside Iran (for example ArvanCloud DNS or the provider's DNS): add the domain there, put its two nameservers in the nic.ir panel, then add `A` records `@` and `api` to the server address with the CDN proxy **off** (with it on, Caddy gets no certificate and the server sees the CDN's address instead of the client's, which breaks the access log duty). Check with `dig +short dalanet.ir`. Do this first: Caddy asks Let's Encrypt for certificates as soon as it starts. Before the domain is ready, test with `sslip.io` names, which point to the address inside them, for example `203-0-113-10.sslip.io` and `api.203-0-113-10.sslip.io` for the address 203.0.113.10 (they need foreign DNS, so not for the drill). Later run `install.sh` again with the real domains; secrets and data stay.
5. A key pair for the fallback deploy over SSH (your computer or a CI run by hand), on your own machine. It must exist before the next step:

   ```bash
   ssh-keygen -t ed25519 -N "" -C dalan-ci -f ~/.ssh/dalan-deploy
   ```

## 2. Set up the server (once)

From the repository on your own machine (Linux, macOS, WSL or Git Bash; needs `ssh`, `scp`, `curl`):

```bash
git pull
bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
```

The user is root or has sudo. It downloads Caddy here, copies it with `deploy/` to the server and runs `deploy/setup.sh` with sudo. A server with no swap gets a 2 GB swap file (`SWAP_MB`; `0` for none). The build may not use it (OPS-23). The server downloads only Ubuntu packages from its mirror. It is safe to run again.

Result: users `dalan` (service) and `deploy` (builds and deploys; may only `sudo systemctl restart dalan`), PostgreSQL with database `dalan`, Caddy, `rsync` (the deploy needs it), the units `dalan`, `caddy`, `dalan-backup.timer` (with `dalan-backup.path`, `dalan-restore.path` and `dalan-prune.path`), Postfix and OpenDKIM for the login emails, `/etc/dalan/domains.env` (the domains; written each run) and `/etc/dalan/dalan.env` with a new database password, signing key and push keys. The secrets are made once and never overwritten; setup only adds the email lines at the end when it has no `Notification__Smtp__Host` line.

Admin phone and SMS go in as settings of the same command. Run it again to change them, or to move to new domains; it restarts the server by itself:

```bash
# Before SMS.ir is ready: login codes go to the server log, only for ADMIN_PHONES.
ADMIN_PHONES=<your mobile; several are comma separated> SMS=log bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
# Read a code on the server:
journalctl -u dalan | grep "login code"
# SMS.ir (the API key from the panel, "توسعه‌دهندگان"). read -s keeps the key out of the shell history:
read -rs SMSIR_KEY && export SMSIR_KEY
SMS=smsir bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
```

The number of the approved OTP template (SMS.ir panel, "ارسال سریع") goes in the admin panel as `Notification:SmsIr:TemplateId`; the code variable of the template text is `Notification:SmsIr:CodeParameter` (start `CODE`, for `#CODE#`). Until SMS.ir approves the template every send fails with SMS.ir status 113 in the log.

The SMS must end with the line `@dalanet.ir #123456` (the site domain, alone on the line), so Android and iPhones read the code by themselves (CLI-59). SMS.ir takes `#CODE#` as the variable, so that line needs one more `#`: `##CODE#`. The approved template (2026-11-24, checked on Android and iPhone):

```
کد ورود به دالان: #CODE#

@dalanet.ir ##CODE#
```

Without an SMS provider nobody can log in: the first login is always by SMS.

If the secrets in `dalan.env` were seen by someone else (for example pasted in a chat), make new ones: `ROTATE_SECRETS=1 bash deploy/install.sh ...` (same arguments). Everyone must log in again and browsers subscribe to push again.

### Button icon converter (OPS-30)

Setup installs Ubuntu's `librsvg2-bin` and `librsvg2-2` and starts `dalan-icon.socket`. Keep both packages up to date. For [USN-8891-1](https://ubuntu.com/security/notices/USN-8891-1) the fixed version on Ubuntu 26.04 is `2.61.3+dfsg-3ubuntu0.1`, on 24.04 it is `2.58.0+dfsg-1ubuntu0.1`.

Only the dalan group can submit a drawing at `/run/dalan-icon/convert.sock`. Each connection starts a separate `dalan-icon@.service` with no network, a 256 MB memory limit and a five-second deadline. Parser output goes to the socket and diagnostics are discarded to keep file contents out of logs. Check `systemctl status dalan-icon.socket` and `journalctl -u 'dalan-icon@*'` if uploads fail. Dalan can serve existing pictures and messages while the converter is down. The database backup includes the converted pictures.

### Login emails (own mail)

The server sends the login emails itself, from `no-reply@<site domain>`: Postfix sends only, listens only on `127.0.0.1`, and OpenDKIM signs each mail (key `/etc/dkimkeys/dalan.private`, made once). Setup writes these lines to `dalan.env`, so there is nothing to fill in:

```
Notification__EmailProvider=smtp
Notification__Smtp__Host=127.0.0.1
Notification__Smtp__Port=25
Notification__Smtp__StartTls=false
Notification__Smtp__From=Dalan <no-reply@dalanet.ir>
```

At the end setup prints three TXT records. Add them in the DNS panel (Arvan: DNS, records, add a TXT record; the cloud icon of `dalanet.ir` must be off, because SPF uses its A record):

| Name | Value |
|---|---|
| `@` | `v=spf1 a -all` |
| `dalan._domainkey` | `v=DKIM1; h=sha256; k=rsa; p=...` (from the setup output, or `sudo cat /etc/dkimkeys/dalan.txt`) |
| `_dmarc` | `v=DMARC1; p=none` |

Reverse DNS (PTR) is not needed: on the first server it stayed the provider default and login emails still reached the Gmail inbox (2026-11-22). Only if a mail provider rejects us, set the PTR of the server address to `dalanet.ir` in the server provider's panel.

Check:

```bash
timeout 8 bash -c '</dev/tcp/gmail-smtp-in.l.google.com/25' && echo "port 25 open"   # the provider may block it
sudo opendkim-testkey -d dalanet.ir -s dalan -vvv                                     # "key OK" after DNS is live
journalctl -u postfix -n 30                                                            # status=sent, or why not
```

Then log in with your Gmail address on the site; in Gmail, "Show original" should say SPF, DKIM and DMARC: PASS. Mail from a new address often lands in spam; the login screen tells people to look there. When the international internet is cut, foreign mailboxes cannot be reached, so email login stops and SMS login keeps working. To test without mail: `Notification__EmailProvider=log` and `Notification__LogEmailAddresses=<your email>` at the end of `dalan.env`, then `journalctl -u dalan | grep "login code"`. An email user (level 1) can use bots; to build bots the user must verify a mobile number in the account screen (level 2).

### Log in with GitHub (optional)

1. On GitHub: Settings, Developer settings, OAuth Apps, **New OAuth App** (direct link: https://github.com/settings/applications/new).
2. Application name `Dalan`; Homepage URL `https://dalanet.ir`; Authorization callback URL `https://dalanet.ir/api/auth/github/callback` (your site domain). Leave "Enable Device Flow" off. **Register application**.
3. Copy the **Client ID**. Press **Generate a new client secret** and copy it (GitHub shows it once).
4. On your own machine, run `install.sh` again with the two values. It writes them into `dalan.env` and restarts Dalan; nothing else changes:

   ```bash
   GITHUB_CLIENT_ID=<client id> GITHUB_CLIENT_SECRET=<client secret> \
     bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
   ```

The login card then shows "Log in with GitHub" first. GitHub users are level 1, like email users. When the international internet is cut, GitHub cannot be reached and the card says to use email or SMS.

### Log in with Google (optional, OPS-26)

Off until the two values below are on the server. The open task is `openspec/changes/m83-google-login-setup`.

1. **Can the server reach Google?** Log in to the server (`ssh root@<server>`) and run `curl -sI https://oauth2.googleapis.com/token | head -1`. A line like `HTTP/2 404` or `405` is good. No answer means Google login cannot work from this server; stop here.
2. **Project.** Open https://console.cloud.google.com and sign in with the Google account that will own the client. At the top, the project list, **New project**, name `Dalan`, **Create**, then select it.
3. **Consent screen.** Menu (top left), **APIs & Services**, **OAuth consent screen** (it opens **Google Auth Platform**), **Get started**:
   - App name `Dalan`; user support email: your email. **Next**.
   - Audience: **External**. **Next**. Contact email: your email. **Next**, accept, **Create**.
   - **Branding**: App home page `https://dalanet.ir`; Authorized domains: add `dalanet.ir`. **Save**.
   - **Data access**: **Add or remove scopes**, tick only `openid`, `.../auth/userinfo.email` and `.../auth/userinfo.profile`. **Update**, **Save**. These need no Google review.
   - **Audience**: **Publish app**, **Confirm**. While it says "Testing", only the test users you add can log in.
4. **Client.** **Clients**, **Create client**: Application type **Web application**, name `Dalan`. Under **Authorized redirect URIs**, **Add URI**: `https://dalanet.ir/api/auth/google/callback` (exactly; your site domain). Leave "Authorized JavaScript origins" empty. **Create**. Copy the **Client ID** (ends in `.apps.googleusercontent.com`) and the **Client secret** (starts with `GOCSPX-`); keep the secret only in the next step.
5. **Put them on the server, from GitHub.** github.com/bezzad/Dalan, **Settings**, **Secrets and variables**, **Actions**, **New repository secret**: name `GOOGLE_CLIENT_ID`, value the client id, **Add secret**. Again for `GOOGLE_CLIENT_SECRET`. Then **Actions**, **server-setup**, **Run workflow**, branch `main`, **Run workflow**. It writes `Identity__Google__ClientId`, `ClientSecret` and `CallbackUrl` into `/etc/dalan/dalan.env` and restarts Dalan.

   Without GitHub (it cannot reach the server), from your computer instead:

   ```bash
   GOOGLE_CLIENT_ID=<client id> GOOGLE_CLIENT_SECRET=<client secret> \
     bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
   ```

6. **Check.** Open https://dalanet.ir in a private window: the login card shows "Log in with Google". Log in once. `ssh root@<server> grep -c Identity__Google__ /etc/dalan/dalan.env` prints `3`.

Google users are level 1. A Google email that an account has is that account. To turn it off: delete the three `Identity__Google__` lines from `dalan.env` and `systemctl restart dalan` (and the two GitHub secrets, or the next setup run writes them again). If the secret leaks: **Clients**, `Dalan`, **Add secret**, put the new one in `GOOGLE_CLIENT_SECRET`, run `server-setup`, then disable the old secret.

### Sites (Layer 2, optional)

Users' sites live on their own registered domain (ours: `dalans.ir`), never under the site domain (SITE-13). The site agents connect to the tunnel host, `tunnel.<site domain>` unless `TUNNEL_DOMAIN` says another.

1. DNS: an `A` record `tunnel` in the site domain, and in the sites domain an `A` record `*` (and `@` if you like), all to the server address with the CDN proxy **off**.
2. Run `install.sh` again with the sites domain. Give `SITES_DOMAIN` (and `TUNNEL_DOMAIN`, if not the default) on **every** later run too: without it, sites are off again.

   ```bash
   SITES_DOMAIN=dalans.ir bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
   ```

3. Check: `curl -fsSL https://dalanet.ir/install.sh | head -3`, then on any computer install the agent, make a key in "My apps" and run a site. Caddy gets each site's certificate on its first visit (a few seconds), only for names Dalan knows (SITE-17).

4. Demo links (`dalan demo <port>`, `https://dalans.ir/<id>/` for 24 hours): on by themselves with the sites domain. Setup writes `Sites__DemoHost` (the same as `SITES_DOMAIN`) into `domains.env`; it needs an `A` record for the bare `dalans.ir`. Caddy gets the certificate of the bare host on its first visit, after Dalan says yes (SITE-17).

Limit: Let's Encrypt gives about 50 new certificates per registered domain per week, so about 50 new site names a week. After buying the sites domain, ask for it on the Public Suffix List (https://github.com/publicsuffix/list), so a site cannot set cookies for the other sites. Before the domain is ready, test with sslip.io: `SITES_DOMAIN=203-0-113-10.sslip.io` gives `name.203-0-113-10.sslip.io` (it needs foreign DNS, so not for the drill).

The agent files come with each deploy (`/opt/dalan/current/agent`, DEL-08); `/downloads/<file>` serves them. A second download door, `/downloads/v3/<file>`, is for `dalan` 3 and newer (AGT-40): its folder is `/opt/dalan/current/agent-v3`. While that has no `manifest.json` the door is empty and answers with the files of `/downloads`, which a program reads as "up to date". The old door stays on 2.x for ever: an installed `dalan` reads only that one.

### One certificate for every site (OPS-18, optional)

Without it each site gets its own certificate on its first visit, so in an internet shutdown a new site has no HTTPS. With it the server keeps one Let's Encrypt certificate for `*.<sites domain>`, made with a DNS challenge at ArvanCloud by lego, and Caddy uses it for every site host, also new ones, with no question to anyone.

1. ArvanCloud panel, the account that holds the sites domain (done for `dalans.ir`, 2026-11-28):
   1. IAM (user management): make a **machine user**, for example `dalan`, and make an API key for it. Copy the key; Arvan shows it once.
   2. IAM, **resource management** (access rules): give the machine user DNS administrator access **on the resource `dalans.ir`** (only DNS). A role on the user alone is not enough: then Arvan answers 403 "access restricted" and lego fails with `dns01: error presenting token`.
2. On your computer, update the repository first: `git checkout main && git pull`. A detached HEAD or an old branch has an old `install.sh` with no wildcard part (then the server has no `dalan-cert` unit). Check: `grep -c ARVAN_API_KEY deploy/install.sh` prints more than 0. Then run `install.sh` once with the key, written exactly as ArvanCloud shows it: `Apikey <key>`. `install.sh` downloads lego (`LEGO_VERSION`, default 5.8.0) on your computer, checks its SHA-256 and copies it; the key goes in a file, never on a command line. Both settings go before `bash` on the same line. The run prints `lego <version>` and `Wildcard certificate of the sites (OPS-18)`.

   ```bash
   SITES_DOMAIN=dalans.ir ARVAN_API_KEY='Apikey xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx' \
     bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub
   ```

   Optional `CERT_EMAIL=<you@example.com>`: the Let's Encrypt account email. Later runs need no key: the server keeps it. The last line of setup ("Next: the first deploy") is the same on every run; a server that already runs needs no deploy.
3. Check on the server (setup starts the first run at once):

   ```bash
   journalctl -u dalan-cert -n 40 --no-pager      # the full lines; the error is often at the end of a long line
   ls -l /etc/caddy/certs /etc/caddy/wildcard.caddy
   ```

   After a fix in Arvan, run it again: `sudo systemctl start dalan-cert`. A new key: run `install.sh` again with it.

How it works: the key is in `/etc/dalan/arvan.env` (root, 600), read only by `dalan-cert.service`. `dalan-cert.timer` runs `/opt/dalan/tools/wildcard-cert.sh` every day at about 04:17 Tehran time (a missed run runs at boot): `lego run --dns arvancloud -d '*.<sites domain>' --renew-days 30 ...` in `/var/lib/dalan-cert`. Only when lego made or renewed the certificate, its deploy hook copies it to `/etc/caddy/certs` (key `root:dalan-cert 640`; Caddy is in that group), writes the site block `/etc/caddy/wildcard.caddy` (the Caddyfile imports `wildcard*.caddy`) and reloads Caddy (`systemctl reload caddy`, on its admin socket `/run/caddy/admin.sock`): the running Caddy takes the new certificate, no connection is refused. A deploy never touches Caddy (it restarts only `dalan`). Run it now: `sudo systemctl start dalan-cert`.

In a shutdown: lego cannot reach Let's Encrypt or ArvanCloud's API, so renewal fails (the journal says so) and the certificate stays in use. It renews at 30 days left, so a shutdown can last 30 to 90 days before HTTPS of the sites ends. The bare sites domain (demo links) is not in `*.<sites domain>`: it still gets its own certificate.

### A new computer for the owner

Only `install.sh`, `scripts/ci.sh` (the tests, docs/TESTING.md) and SSH need your own computer; the server builds main itself. On the new computer (Linux):

1. The repository is private, so the clone needs your GitHub login: `gh auth login`, then `gh repo clone bezzad/Dalan && cd Dalan`. Or, with your SSH key in GitHub (Settings, SSH and GPG keys): `git clone git@github.com:bezzad/Dalan.git`.
2. Your own SSH key: `ssh-keygen -t ed25519`, then put `~/.ssh/id_ed25519.pub` on the server. From the old computer: `ssh-copy-id -i <new key>.pub root@<server>`; with no old computer, paste it into `/root/.ssh/authorized_keys` from the provider's web console. Check: `ssh root@<server>` asks no password.
3. The CI public key, which `install.sh` needs: `ssh root@<server> cat /home/deploy/.ssh/authorized_keys > ~/.ssh/dalan-deploy.pub`. The CI private key stays only in the GitHub secret; if it is lost or leaked, make a new pair (section 1, step 5), run `install.sh` with the new `.pub`, and put the new private key in `DEPLOY_SSH_KEY`.
4. Run `install.sh` again with the same settings when needed. `dalan.env` on the server keeps every secret, so nothing else moves with you.

### Setup from GitHub (OPS-21)

Workflow `server-setup` runs `install.sh` on a GitHub runner, so your computer is not needed. It runs after each merge to main that changes `deploy/`, `global.json` or `pr-checks.yml`, and by hand (Actions, `server-setup`, "Run workflow"). It sends `SITES_DOMAIN`, `ARVAN_API_KEY` and `PULL_DEPLOY=1` (a new .NET SDK or Node reaches the server by itself); the other settings stay as the server has them. It reads the deploy user's key from the server, so `DEPLOY_SSH_KEY` stays the same. It waits for a deploy by hand, and the other way round.

| Repository secret (Settings, Secrets and variables, Actions, tab Secrets; m99) | Value |
|---|---|
| `SERVER_ROOT_SSH_KEY` | a private key whose `.pub` is in `/root/.ssh/authorized_keys`; best a new pair only for this (`ssh-keygen -t ed25519 -f ~/.ssh/dalan-root -N ''`, then `ssh-copy-id -i ~/.ssh/dalan-root.pub root@<server>`) |
| `DEPLOY_HOST`, `DEPLOY_KNOWN_HOSTS` | the same as for `ci`: root logs in to the server in `DEPLOY_HOST`. A new server: change these two |
| `ARVAN_API_KEY` | `Apikey <key>` |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | optional: "Log in with Google" (section "Log in with Google") |

Variables (optional): `SITE_DOMAIN`, `API_DOMAIN`, `SITES_DOMAIN`. In a private repository on GitHub Free the secrets and variables of an environment are ignored (only GitHub Pro has them), so keep every secret and variable at the repository level; the workflows read the repository ones when the environment has none. "GitHub cannot reach" in the log means the server or the border blocks foreign addresses on port 22: run `install.sh` from your computer.

A bot you run at home (for example ArcaneBot) needs only its token and `https://api.<domain>`; the site page `/guide` has the steps.

## 3. Deploy

The server builds `main` itself (OPS-16, next section): merge a pull request after CI passed, and the new release runs a few minutes later. GitHub CI runs only by hand; a normal run is Linux only (DEL-10, docs/TESTING.md).

A deploy restarts Dalan. On a stop, live streams, long polls and site tunnels end at once (tunnels close with status 1001 and the agent reconnects), so the server exits within `Dalan:StopGraceSeconds` (5; OPS-03) and the gap is that plus the start, a few seconds. `Dalan:ShutdownTimeoutSeconds` (30) is only the limit for a normal request still running.

Visitors do not see that gap (OPS-22, m73): Caddy asks `/ready` on `127.0.0.1:5000` every second and, while Dalan is down or not ready, holds each request (POST too) and sends it when Dalan is back, for at most `DALAN_UPSTREAM_WAIT` (60s; keep it more than `Dalan:ShutdownTimeoutSeconds`). Another value: `sudo systemctl edit caddy`, add `[Service]` and `Environment=DALAN_UPSTREAM_WAIT=90s`, then `sudo systemctl restart caddy`; `install.sh` keeps that file. The page is only slower for a few seconds. Two Dalan processes side by side are not possible: the bot queues, live updates and tunnels are in memory (`docs/ARCHITECTURE.md`, decision 78). The Caddyfile reaches the server only by `install.sh`: a server set up before m73 needs one more run.

The fallback, over SSH with `deploy/deploy.sh`: it sends the release with `rsync` to a new folder (only the parts that differ from the current release go over the network), checks `/ready` after the switch and rolls back by itself. It opens one SSH connection with up to 5 tries of 30 seconds (`SSH_TRIES`, `SSH_TIMEOUT`), because the link to Iran stalls now and then.

- From your computer, when the server cannot reach GitHub: `bash scripts/build-release.sh out`, then `DEPLOY_HOST=root@<server> SYSTEMCTL=systemctl bash deploy/deploy.sh out manual-<name> "$(bash deploy/version.sh . HEAD)"` (on main, with its whole history) and `ssh root@<server> chown -R deploy:deploy /opt/dalan/releases`.
  A release with no signed agent files keeps the server's ones (DEL-06).

The agent (`dalan`) for every system comes only from workflow `agent-release` (DEL-15): it starts by itself after a merge to main that changes `agent/`, and by hand (Actions, `agent-release`, "Run workflow" on `main`). It builds the six files, signs them and puts them in the running release's agent folder with `deploy/agent-deploy.sh` (no restart; it waits while the server builds), then tags `agent-vX.Y.0`. A release of 3 or higher goes in `agent-v3`, any other in `agent`; the signed version decides (DEL-25). The server's own builds keep every file and manifest of both folders. After each release workflow `agent-keep` starts by itself: when the commit has the file `agent/BRIDGE` (the last full 2.x, with the console inside) it keeps the signed files in the GitHub Release `agent-v<version>` (DEL-26); for any other version it does nothing. `agent-release` needs these repository secrets (Settings, Secrets and variables, Actions; before m99 they were in the environment `production`, which a private repository on GitHub Free ignores):

| Secret | Value |
|---|---|
| `DEPLOY_HOST` | `deploy@<server>` |
| `DEPLOY_SSH_KEY` | the private key: the whole output of `cat ~/.ssh/dalan-deploy` |
| `DEPLOY_KNOWN_HOSTS` | the output of `ssh-keyscan <server>` |
| `AGENT_SIGNING_KEY` | DEL-11: the private key that signs `agent/manifest.json` (ECDSA P-256, PKCS#8 PEM). Its public key is in `agent/Dalan.Agent/ReleaseManifest.cs`. Made on 2026-12-02; a release with no key stops. A new key: `openssl ecparam -name prime256v1 -genkey -noout \| openssl pkcs8 -topk8 -nocrypt -out key.pem`, the public part with `openssl ec -in key.pem -pubout`; installed agents trust only the old key until they are installed again. |

"Connection closed by <server> port 22" or "No SSH connection" in a deploy log is a stall: run it again. On the server, `journalctl -u ssh | grep 'Timeout before authentication'` shows it. A server set up before 2026-11-19 may not have `rsync`: run `install.sh` again, or `sudo apt-get install rsync`. A change of `dalan.env` by hand needs `sudo systemctl restart dalan`.

Check: `https://dalanet.ir` opens, SMS login works, your number sees the admin area. Logs: `journalctl -u dalan -f`.

If the deploy says "not ready", read the error on the server (the first line is for an error at start, the second for one in the JSON log):

```bash
journalctl -u dalan -n 200 -o cat --no-pager | grep -v '^{"Timestamp' | tail -n 25
journalctl -u dalan -o cat -n 300 | grep -m1 '"Exception"' | python3 -c 'import json,sys; print(json.loads(sys.stdin.read())["Exception"][:1500])'
```

"ASN1 corrupted data" means a signing key from a `setup.sh` before 2026-11-18 (SEC1 instead of PKCS#8). Make a new one:

```bash
NEW=$(openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 | openssl pkcs8 -topk8 -nocrypt -outform DER | base64 -w0)
sudo sed -i "s|^Identity__SigningKey=.*|Identity__SigningKey=$NEW|" /etc/dalan/dalan.env && sudo systemctl restart dalan
```

The key of "Login with Dalan" (AUTH-42) is `Identity__OAuthSigningKey` in `dalan.env` (setup.sh makes it once). A server set up before milestone 39 makes it itself at the first start in `/var/lib/dalan/oauth-signing-key` (mode 600). Keep a copy of that file or line with `dalan.env`, and never change it: each site's user ids come from it. The ID token keys rotate by themselves (AUTH-65, `Identity:OAuthKeyRotateDays`); they live sealed in the database and only this key opens them.

The cookie keys of passkey sessions, site logins and file links (OPS-26) are in `/var/lib/dalan/keys` (the unit's `StateDirectory`, or `Dalan__KeyFolder`; the service makes the folder, mode 700; no unit change needed). A restart or deploy keeps them, so nobody is logged out; delete the folder and restart to log everyone out of the sites.

### The server builds main itself (OPS-16)

The main way a release reaches the server (DEL-06). The server needs GitHub, but nothing else from abroad after the first build (NuGet and npm packages stay in `/home/deploy`).

1. On your computer: `PULL_DEPLOY=1 SITES_DOMAIN=dalans.ir bash deploy/install.sh root@<server> dalanet.ir api.dalanet.ir ~/.ssh/dalan-deploy.pub`. It downloads the .NET SDK (the version in `global.json`, newest patch) and Node (the major version in `ci.yml`) here, about 300 MB, and copies them; the server downloads neither. They stay in `~/.cache/dalan-install` (`DALAN_CACHE`), so a later run downloads only a new version. Give `PULL_DEPLOY=1` again only to update them.
2. Setup makes the GitHub key and prints it. Add it to GitHub read-only (below).
3. `dalan-pull.timer` runs every minute. Each run asks GitHub only for `refs/heads/main` (`git ls-remote`, small); no other branch is ever fetched or built. A new commit is fetched, built in a new folder (about 5 minutes, low priority), smoke-tested on `/health` (no database), and deployed with `deploy.sh`: switch, restart, `/ready`, rollback when not ready. Only the last 5 releases are kept. A lock keeps two runs from overlapping. Watch: `journalctl -u dalan-pull -f`. Start a run now: `sudo systemctl start dalan-pull`. The script setup installed (`/opt/dalan/tools/pull-deploy.sh`) only fetches; then the commit's own `deploy/pull-deploy.sh` builds and deploys it, so a change to that script needs no new setup. An installed copy from before this passes no version; `deploy.sh` (from the commit) then works it out itself (`deploy/version.sh`).
4. Units and root tools update themselves (OPS-27): after a good deploy the commit's `deploy/*.service|timer|path|sh` go to `/opt/dalan/staged`, and `dalan-units.path` (root) runs `units.sh`, which installs the changed ones (only Dalan's own names, only units the server already has), reloads systemd and restarts what changed. A new unit still needs `install.sh`; the journal names it: `journalctl -u dalan-units`. A server set up before this needs one `install.sh` run to get the watcher.

The live version (OPS-17) is `v<main>.<major>.<revision>`: `VERSION` in the repository holds `<main>` (raise it for a bigger step; it starts at `<main>.0.0`). A commit of main that changes code raises `<major>`; one that changes only `openspec/`, `docs/` or `*.md` raises `<revision>` (`deploy/version.sh`). The changelog (`/changelog`) shows only main and major releases. The 12-character commit is next to it: `curl -s http://127.0.0.1:5000/health`, or the small line at the bottom of every public page. `releases/<sha>/version.env` holds both.

The server skips a site build when all changes since the running release are under `agent/`, `.github/`, `openspec/`, `docs/` or `tests/` (OPS-29). The client tests read `docs/UI.md` and `docs/PAGES.md`, and the build uses `tests/delivery/release_smoke_test.sh` and `tests/delivery/agent_smoke_test.sh`, so changes to these four files still build. `/opt/dalan/pull-skipped` holds the skipped commit. The footer and changelog update on the next site deploy, which counts the full history (OPS-17).

A failed build or a deploy that rolled back is not tried again: `/opt/dalan/pull-failed` holds its commit and the journal has the reason. Push a fix to `main`. A failed `git ls-remote` or fetch (GitHub slow or cut) is tried again on the next run. The full .NET tests do not run here (they need a test database server; `scripts/ci.sh` runs them): the server checks the client and runs the release smoke test. It reuses signed downloads and builds Linux x64 only when the door selected by `agent/VERSION` lacks a signed Linux download (DEL-25). The standalone fallback build still includes Linux x64.

The build can never freeze the server (OPS-23, m73). On 2026-11-29 the whole server (site, SSH, ping) stopped during a build on 4 GB of memory with no swap. Now `dalan-pull.service` is slowed above `MemoryHigh=2G` and killed at `MemoryMax=2560M` (no swap, `CPUWeight=20`), and when memory runs out the kernel kills the build (`OOMScoreAdjust=500`) before Dalan (`-500`). A killed build is a failed build: the running release stays and `journalctl -u dalan-pull` says so. `pull-deploy.sh` turns off the MSBuild and compiler servers, so nothing of the build stays in memory. The unit lines need `install.sh` once (with `PULL_DEPLOY=1` only to update the tools); the `pull-deploy.sh` part comes with the next build. Check: `systemctl show dalan-pull -p MemoryMax` (2684354560) and `systemctl show dalan -p OOMScoreAdjust` (-500). If builds keep hitting the cap, add swap (`SWAP_MB`, section 2) or raise the cap; never remove it.

#### The GitHub deploy key

Setup does the server part. The same by hand, as the user `deploy` on the server:

```bash
sudo -iu deploy
ssh-keygen -t ed25519 -N '' -C dalan-pull@dalanet.ir -f ~/.ssh/github
cat > ~/.ssh/config <<'EOF'
Host github.com
  HostName ssh.github.com
  Port 443
  User git
  IdentityFile ~/.ssh/github
  IdentitiesOnly yes
  StrictHostKeyChecking yes
EOF
# GitHub's host keys for port 443 (deploy/setup.sh has the full lines). Compare the fingerprints with
# docs.github.com "GitHub's SSH key fingerprints", for example ED25519 SHA256:+DiY3wvvV6TuJJhbpZisF/zLDA0zPMSvHdkr4UvCOqU
ssh-keyscan -p 443 ssh.github.com > ~/.ssh/known_hosts && ssh-keygen -lf ~/.ssh/known_hosts
cat ~/.ssh/github.pub          # the key for GitHub
```

Port 443, because port 22 to GitHub is often closed from Iran. If GitHub changes a host key, update the lines in `deploy/setup.sh` and run `install.sh` again.

This key keeps working when the repository is private: a deploy key reads a private repository too, and it is the server's only way to GitHub. Keep it read-only (Deploy keys shows "Read-only"), and delete the keys of old servers.

On GitHub, read-only: repository Settings, Deploy keys, **Add deploy key**, title `dalan-server`, paste the key, leave **Allow write access** off. Or from your computer, with the key copied there (`scp root@<server>:/home/deploy/.ssh/github.pub dalan-server.pub`):

```bash
gh repo deploy-key add dalan-server.pub --repo bezzad/Dalan --title dalan-server   # read-only unless --allow-write
```

Check on the server: `sudo -iu deploy git ls-remote git@github.com:bezzad/Dalan.git refs/heads/main` prints one commit.

## 4. Backups and moving the server

`dalan-backup.timer` makes one archive every day: `/var/backups/dalan/dalan-<date>-<time>.tar.gz` (OPS-11). It holds the database, `dalan.env` (all secrets), `arvan.env`, `backup.env`, `/var/lib/dalan` (chat files, the "Login with Dalan" key and the cookie keys), the DKIM key and the wildcard certificate. Not `domains.env`: setup writes it. After each backup `prune.sh` deletes the old ones (OPS-25), uploads too: by the admin's choice on the page (the newest N backups, or the last N days), else 14 days (`BACKUP_KEEP_DAYS` in `/etc/dalan/backup.env`). The newest archive always stays.

The admin does it in the dashboard, **Admin, Backup** (`/dashboard/admin/backup`): Back up now, Download, Upload a backup, Restore, Delete, and what the daily backup keeps. The page only writes a request file; `dalan-backup.path`, `dalan-restore.path` and `dalan-prune.path` run the scripts as root (OPS-20). The result of each run is in `backup-status` and `restore-status` (on the page) and in `journalctl -u dalan-backup -u dalan-restore -u dalan-prune`. A backup that stays "Deleting…" means `install.sh` has not run since m82: run it once more.

If a button says the server cannot write to the backup folder (`backup_not_ready`), `install.sh` has not run since the backup page came (m41): run it once more with the same settings. It makes `/var/backups/dalan/uploads` and `requests`, installs the units and the new `dalan.service`, and restarts Dalan. Check on the server: `ls -ld /var/backups/dalan/requests` (owner `dalan`) and `systemctl cat dalan | grep ReadWritePaths`; `journalctl -u dalan | grep 'backup folder'` shows the real error.

An archive has every secret of the server: keep downloaded ones in a safe place, never in a commit or a chat. On your computer, the folder `db-backups/` in the repository is ignored by git (so is any `dalan-*.tar.gz`). A backup of the running server into it: `bash db-backups/pull.sh` (it prints the new file; another server: `DALAN_SERVER=root@<server>`).

**Move to a new server:**
1. On the old server: Back up now, then Download (or `scp root@<old>:/var/backups/dalan/dalan-<newest>.tar.gz .`).
2. Set up the new server with the same domains and settings (section 2). Point the DNS records to it.
3. Restore, one of:
   - Dashboard: log in with an admin phone (turn on two-step login), Admin, Backup, Upload a backup, then Restore on it and type `RESTORE`.
   - Command line: `scp dalan-<date>.tar.gz root@<new>:/var/backups/dalan/`, then `sudo /opt/dalan/tools/restore.sh dalan-<date>.tar.gz`.
4. Run `install.sh` once more with the same settings: it installs the certificate timer when the backup had `arvan.env`, and keeps every restored secret.

After a restore everyone logs in again, the admin too: the sessions' key is the old server's. `restore.sh` restores the database into a new database first, so a dump that does not restore leaves the server as it was. It never takes units, programs or `domains.env` from an archive.

A server set up before m41 needs `install.sh` run once more for the new folders and units.

### Move to another provider (checklist)

Done once, 2026-11-30: webdade (80.244.7.112, hardware fault at the host) to an ArvanCloud cloud server (95.38.185.233), with steps `install`, the owner's own backup and `dns`, about 5 minutes down. The backups were only on the old server, so keep a downloaded one somewhere else too.

**From GitHub, when the old server still runs (OPS-24).** Workflow `server-move` (Actions, server-move, Run workflow; the old server is the one in `DEPLOY_HOST`) does the steps below except DNS and secrets. Before it: the public key of `SERVER_ROOT_SSH_KEY` in `/root/.ssh/authorized_keys` on the new server (`ssh-copy-id -i <key>.pub root@<new>`), TCP 22, 80, 443 open in its firewall, and the output of `ssh-keyscan <new>` added under the old lines of `DEPLOY_KNOWN_HOSTS`. Then three runs, each with `new_server` = the new address:

1. `prepare`: `install.sh` on the new server with the old deploy key and the old GitHub key (GitHub needs no new deploy key), then its first build. The old server runs on.
2. `cutover`: the signed agent files of both download doors go to the new server (DEL-25); then the old server stops (Dalan and its build timer), makes a last backup, which is restored on the new one; `install.sh` runs again. Then every A record at ArvanCloud in the site domain and the sites domain that holds the old address gets the new one (`ARVAN_API_KEY` needs DNS access to both domains), and `finish` runs. If a step fails before that, the old server starts again. A few minutes down.
3. `finish` (only after moving DNS records by hand): checks the domains point to the new server, restarts Caddy there for the certificates, checks the site.

With your own backup file instead (no login to the old server): `install` (it prints the new server's GitHub key: add it as a deploy key, read-only), wait for the first build (`curl -s http://127.0.0.1:5000/health` on the new server), restore the backup there (`scp` it to `/var/backups/dalan/`, then `/opt/dalan/tools/restore.sh <name>`), then `dns`. What the old server got after your backup is not moved.

The signed agent files are in no backup. When the old server is gone, put them on the new one after its first build: the newest agent with a run of `agent-release` (Run workflow on `main`), and, once `dalan` 3 is out, the bridge for the old door with `gh release download agent-v<bridge version> -D bridge && DEPLOY_HOST=deploy@<new> bash deploy/agent-deploy.sh bridge`.

Last, set `DEPLOY_HOST` to `deploy@<new>`. The rest by hand:

1. New server (section 1). At Arvan: panel.arvancloud.ir, Cloud Server (سرور ابری), create a server (ابرک) in an Iranian region, Ubuntu (newest LTS), the plan, your `~/.ssh/id_ed25519.pub` as its SSH key, a security group with TCP 22, 80, 443. The Ubuntu image may log in as `ubuntu`, not `root`: `install.sh` works with either (it uses sudo). To log in as root later: `sudo cp ~/.ssh/authorized_keys /root/.ssh/`.
2. On your computer the old host key is wrong now: `ssh-keygen -R <old address>`.
3. `install.sh` with the same settings as before (section 2: `SITES_DOMAIN`, `ARVAN_API_KEY`, `PULL_DEPLOY=1`, `ADMIN_PHONES`, `SMS=smsir` with `SMSIR_KEY`, GitHub and Google values). Without a backup, a fresh server has new secrets: everyone logs in again; data stays on the old server.
4. DNS at Arvan, every `A` record to the new address, CDN off: `@`, `api`, `tunnel` in the site domain; `@`, `*` in the sites domain. Check: `dig +short dalanet.ir`. The certificates come by themselves after that.
5. Mail: the new server has a new DKIM key: replace the `dalan._domainkey` TXT record (setup prints it). SPF (`a`) follows the `A` record. Check that port 25 is open (section 2); if not, ask the provider to open it.
6. GitHub: the new server makes a new deploy key; add it (section 3, "The GitHub deploy key") and delete the old `dalan-server` key. In Settings, Environments, `production`, update `DEPLOY_HOST` (`deploy@<new address>`) and `DEPLOY_KNOWN_HOSTS` (`ssh-keyscan <new address>`).
7. SMS.ir: if the API key is limited to server addresses, add the new address in the SMS.ir panel.
8. The old data, when the old server is back: Back up and Download there, then restore it on the new server (above). A restore replaces the database, so what was made on the new server before it is lost; do it soon. Then cancel the old server.

## 5. Shutdown drill

The drill blocks every new outbound connection from the server, as if international links were cut. Users, bots and SSH still come in.

1. Optional allow list `/etc/dalan/drill-allow.txt`, one range per line, for the domestic network (for example the Iranian ranges from ipdeny.com, `ir-aggregated.zone`). Without it even SMS.ir and DNS are blocked, which shows what SMS login needs.
2. `sudo /opt/dalan/tools/drill.sh start`. It stops by itself after 60 minutes (`DRILL_MINUTES` in `/etc/dalan/drill.env`).
3. By hand, on a phone on Iranian mobile data with no VPN: open `https://dalanet.ir`, log in by SMS, open ArcaneBot, send a message, press buttons, get replies. ArcaneBot runs on its home machine with only two changes: server address `https://api.dalanet.ir` and the token from "My bots".
4. `sudo /opt/dalan/tools/drill.sh stop`. It prints each blocked address and port. Expected: push services (Google, Apple, Mozilla, Microsoft) and Let's Encrypt (also from `dalan-cert`, OPS-18, if it ran during the drill). Anything else is a bug to fix.

What the drill does not show: in a real shutdown certificates cannot be renewed (renew early; with OPS-18 new sites keep HTTPS until the wildcard certificate ends), push stops (sync still works), and in a total blackout nothing works.
