## MODIFIED Requirements

### Requirement: CLI-137 Logos in the strip
Each name in the strip of names (CLI-105) SHALL have its logo before it, drawn in the page in one colour (rule 7: nothing from another host). The strip SHALL name the apps people write bots for (Telegram, WhatsApp, Discord, Signal, Viber, Messenger), GitHub, ChatGPT and Claude, besides languages and frameworks. No words SHALL stand above the strip (owner, 2026-11-29); its label is only its accessible name.

#### Scenario: Every name has a logo
- **WHEN** the landing page is drawn
- **THEN** every name of the strip has an inline SVG logo, the names include Telegram, WhatsApp, GitHub, ChatGPT and Claude, and no text stands above the logos

## ADDED Requirements

### Requirement: CLI-138 The big pills light up
The hero call and the closing call SHALL get brighter under the mouse or keyboard focus, with a wider coloured glow, like ngrok's (owner, 2026-11-29). With `prefers-reduced-motion` they SHALL not move.

#### Scenario: Mouse over
- **WHEN** the mouse is over "Get started (free)"
- **THEN** the pill is brighter and its glow is wider
