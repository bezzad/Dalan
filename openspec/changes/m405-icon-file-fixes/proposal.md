## Why

The final review of the button icons (m404) found files of common tools that are refused, and a preview that is not what the save gives.

## What Changes

- An SVG with `marker:none` or `filter:none` (Inkscape writes it on each shape), or with `@` in an id, a class or a dropped attribute, is taken.
  What was dangerous stays refused.
- The preview shows icons of sets that put a `class` on the root (Lucide, Bootstrap, Tabler), and draws `currentColor` as the converter does.
- The file button of the form has the border of a plain button (CLI-71).
- Keep room for short labels when a row of three inline buttons loses its icons.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `security`: SEC-17, one more scenario.
- `client`: CLI-228 and CLI-229, one more scenario each.

## Impact

`IconFile.cs`, `iconPreview.ts`, `chat.ts`, `app.css`, their tests. No API, data, setting or text of the site changes. Icons that are
already saved stay as they are.
