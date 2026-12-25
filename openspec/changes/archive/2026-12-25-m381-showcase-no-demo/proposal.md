## Why

The owner (2026-12-25): the operable demo in the showcase's console part does not look like the real console, and nobody understands what it does.

## What Changes

- The demo leaves `/showcase` and the design-system gallery, with its code, styles and tests (CLI-205 removed).
- The one button under the phone picture says «اطلاعات بیشتر» / "More information" and opens the console guide, `/guide/console`, in place of `/console` (CLI-202).

The part's title, name, line and pictures, the home page and `/console` stay as they are.

## Capabilities

### New Capabilities

### Modified Capabilities

- `client`: the console part of the showcase.

## Impact

`client` (showcase and gallery), its tests and `docs/`.
