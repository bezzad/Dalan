## Why

The console installed on an iPhone opens an outside link in the app's own browser, apart from Safari. Claude refused the login there ("Couldn't verify your browser. Try again."), so the button to Claude's usage page (CON-464) leads nowhere.

## What Changes

- In the installed console the card has "Copy link" and a short note, in place of the button that opens the page (CON-477).
- When the clipboard refuses, the address shows as text to select, with an error toast.
- In a browser tab nothing changes (CON-464).

## Capabilities

### New Capabilities

### Modified Capabilities

- `console`: the button to Claude's usage page (CON-464, CON-477).

## Impact

The console's page, its browser tests and docs. No server code and no new setting. The console's code is frozen here (DEL-24): the owner approved this fix, and the console's own repository needs it too.
