# m50: a click anywhere on a plan card opens its guide

## Why
The owner (2026-11-28): over a plan card the cursor should be a hand, and a click anywhere on the card should do what
its "Get started" button does.

## What changes
- CLI-109 (new): each plan card on the home page is one link to its guide: a hand cursor over all of it, and a click
  anywhere opens the guide, like "Get started". The button stays for the keyboard and screen readers.
- Only CSS; no server change and no new setting.
