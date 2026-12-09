# m187: every button can be read

## Why
Owner (2026-12-03): on `/guide` the primary "Get started" showed dark green words on a dark card: nothing to read.
`.public a.button` (CLI-170) cleared the background of every link button. The CSS is fixed on main
(`.public a.button:where(:not(.primary))`), but no test looks at colour. First built as m127 on a branch that was never
merged; m127 and CLI-175 were then used by other changes, so this is m187 and CLI-185.

## What changes
- CLI-185: the words of every button and link button have a contrast of at least 4.5:1 against what is behind them. A
  public primary link button keeps its green.
- e2e `contrast.spec.ts` measures it on every public and logged-in page, both languages and themes.

## Not changing
- No new setting.
