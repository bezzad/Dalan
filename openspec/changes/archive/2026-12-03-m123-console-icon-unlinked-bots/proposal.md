# m123: the console icon for a builder's bot with no site link

## Why
The owner still saw no icon on their bot Mofid: m122 needed the bot to be linked to a site by hand (REL-65). The owner
expects the icon on every bot of the PC that has the console.

## What changes
- CLI-153: with no `console_url`, a bot of the signed-in builder gets the builder's console (their passkey site, CLI-164).
  A linked site still wins. Another user's bot gets nothing. Client only, no new setting.
