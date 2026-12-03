# m127: every button can be read

## Why
Owner (2026-12-03): on `/guide` the primary "Get started" showed dark green words on a dark card: nothing to read. `.public a.button`
(CLI-170) cleared the background of every link button, after `a.button.primary` had set the green one. No test looked at colour.

## What changes
- CLI-175: the words of every button and link button have a contrast of at least 4.5:1 against what is behind them. A public
  primary link button keeps its green.
- `.public a.button:not(.primary)` is the transparent one.
- e2e `contrast.spec.ts` measures it on every public and logged-in page, both languages and themes, computer and iPhone.

## Not changing
- No new setting.
