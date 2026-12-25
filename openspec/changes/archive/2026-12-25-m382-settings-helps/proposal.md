## Why

The owner asked for no code names on the admin settings page. After m378 each setting has the control of its kind, but some helps still ask for raw values (`username`, `password`, `contact`) or an English comma, and some name internal codes (`access_denied`, `offline_access`, `userinfo`).

## What Changes

- Only those helps change, in Persian and English: six of lists and check boxes, four of "Login with Dalan".
- A test keeps such words out of every help (CLI-207).

Names the admin really types stay (`CODE`, `mailto:`, `Asia/Tehran`). No key, value, default, title or layout changes.

## Capabilities

### New Capabilities

### Modified Capabilities

- `client`: what the help of a setting may say.

## Impact

`settings.json` of `src/Admin` and the client tests.
