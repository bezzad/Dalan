# Polish the support panel

## Why

On phones the support overlay can let gestures reach the page behind it. The separate search and message forms also make it hard to know where to type and how to send.

## What changes

- Use a small, quiet chat icon at the bottom left in Persian and the bottom right in English.
- Keep a single message composer, a visible Send button and expandable help inside the panel.
- Keep taps, scrolling and focus inside the panel until it closes. Restore the page position afterwards.
- Open the complete history of a selected topic and load more topics when the reader scrolls through the inbox.

## Capabilities

### Modified Capabilities

- `support` updates SUP-05.

## Impact

The PWA support launcher, panel and browser tests. The existing support API keeps its current behavior.
