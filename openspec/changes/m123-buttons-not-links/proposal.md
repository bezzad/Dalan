# m123: buttons, never bare text links

## Why
The owner (2026-12-02, 2026-12-03): the site mixes underlined text links, green text links, icon buttons and real
buttons for the same kind of action. Nowhere on the site may there be a hyperlink-looking link. Every link and action
must be one button style from a written design system, so every future session follows it and cannot drift.

## What changes
- `docs/UI.md` "Buttons and links" is the design system: a table of variants (primary, plain, small, danger, back, icon,
  other site, with AI), the parts that may be an `<a>` without the button look (menu items, whole rows, cards, logo),
  and the one exception: the text of a bot's own message and of the console AI's answer.
- `client/src/buttons.ts`: `linkButton()`, `backButton()`, `smallButton()`. `button.link` (green text) is gone.
- Every bare link in the web app, the public pages and the console becomes a variant (CLI-170, CLI-171, CON-42).
- `client/tests/links.test.ts` fails CI when a new `<a>` is not a button or a listed part, when something is underlined,
  or when Back is text.
- `CLAUDE.md` rule 14 points every session to it.
- The passkey gate page (served by the sites service) follows in a later step of this change, after the thread that
  edits it now has merged.

## Not changing
- Links inside a bot's message (CLI-54) and the console AI's answer: they are content, not our page.
- No new setting.
