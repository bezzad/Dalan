# m81: Each app has its own page

## Why
Owner (2026-11-30): My apps shows every app with all its details at once: the list, then one long "Login with Dalan" card
with three switches, notes and commands for each app. A header and its details must be apart: the list shows only the
apps, and a tap opens one app's page to change it. My bots already works this way (CLI-49).

## What changes
- CLI-39: the list shows each app's name, address and online or offline; the whole row opens the app's page. No Delete
  and no login switches on the list.
- CLI-140: `/dashboard/apps/<name>` is one app's page: the app (address, online or offline, the start command with Copy),
  Login with Dalan for this app only (CLI-97, CLI-139, same switches), and Delete. An unknown name says so, with a way back.

## Decisions (owner reviews)
- A page, not a modal (owner OK, 2026-11-30): the same as My bots; the login card is long for a modal on a phone; the page
  has its own address, so Back, refresh and a shared link work.
- No new setting and no server change: the server already serves `/dashboard/{**rest}`, and the page reads the same
  `mySites` and `loginClients` calls as the list.
