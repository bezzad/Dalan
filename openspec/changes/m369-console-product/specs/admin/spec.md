## ADDED Requirements

### Requirement: ADM-35 Sitemap and robots
`GET /sitemap.xml` SHALL need no session and list the public pages of CLI-203 with full addresses from `Admin:SiteUrl`. `GET /robots.txt` SHALL need no session, name that sitemap, and ask search engines to stay out of `/dashboard`, `/api/` and `/oauth/`.

#### Scenario: Sitemap
- **WHEN** a visitor asks for `/sitemap.xml`
- **THEN** the answer is 200 `application/xml`, valid XML, and has `<site>/`, `<site>/console` and `<site>/guide/console`, and no address of the dashboard or of a chat

#### Scenario: Robots
- **WHEN** a visitor asks for `/robots.txt`
- **THEN** the answer is 200 `text/plain` with `Sitemap: <site>/sitemap.xml` and `Disallow: /dashboard`

#### Scenario: Another site address
- **WHEN** an admin changes `Admin:SiteUrl`
- **THEN** the next `/sitemap.xml` and `/robots.txt` use it

## MODIFIED Requirements

### Requirement: ADM-15 Public addresses and llms.txt
`Admin:SiteUrl` (start `https://dalanet.ir`) and `Admin:BotApiUrl` (start `https://api.dalanet.ir`) SHALL be admin settings. `GET /api/public/settings` SHALL also give them as `site_url` and `bot_api_url`. `GET /llms.txt` SHALL need no session and give a plain text page (`text/plain; charset=utf-8`) in English for AI agents that says how to connect a bot, how to get an access key, how to use the MCP door and the CLI, and what Dalan Console is and how to set it up, with the two addresses from the settings at the time of the call.

#### Scenario: Read llms.txt
- **WHEN** a visitor with no session asks for `/llms.txt`
- **THEN** the answer is 200 `text/plain` and names `https://api.dalanet.ir`, `/api/mcp`, `dalan.mjs` and access keys

#### Scenario: Panel change
- **WHEN** an admin sets `Admin:BotApiUrl` to `https://bots.example.ir`
- **THEN** the next `/llms.txt` and `/api/public/settings` use `https://bots.example.ir`

#### Scenario: The console for an AI agent
- **WHEN** a visitor with no session asks for `/llms.txt`
- **THEN** it has a part "Dalan Console" with `{site}/console`, the install lines of each system, `dalan login`, `dalan console setup --name <name>`, that a person must make the passkey, and "Secure Connection"; it does not say "VPN"
