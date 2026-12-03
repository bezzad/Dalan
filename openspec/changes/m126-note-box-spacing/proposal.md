# m126: note and status boxes have room, and a small button after the sentence

## Why
Owner (2026-12-03), on `/guide/console` on a phone: the "You already have a console" box touched the number of step 1, its
"Open console" button was big and sat inside the sentence, and the sentence read "keeps it. is online.".

## What changes
- CLI-174: every note or status box (`.waiting`, `.console-have`, `.card.problems`) keeps at least 5px from all around it; the
  console box has 32px under it. Its text comes first, then one small (32px) button: `readyView(text, action)` in `flow.ts`.
  Used by the console, bot and site guides. A button in a `.waiting` box is small by CSS.
- The console box says "It is on now." in place of the bare "is online.".
- `docs/UI.md` "Note and status boxes"; e2e `boxes.spec.ts` measures the boxes on every guide (computer and iPhone, both languages).

## Not changing
- No new setting.
