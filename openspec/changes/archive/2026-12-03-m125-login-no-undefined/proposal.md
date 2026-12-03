# m125: the login button shows no "undefined"

## Why
Owner (2026-12-03): on `/guide/bot`, logged out, "Log in" in step 2 opened the login screen with a red "undefined".
The button gave its click event to `showLogin(error)`, which drew the event as an error text.

## What changes
- `showLogin` accepts only a real text key as an error (`loginErrorKey`); the guide and home buttons call `enter()` with no argument.
- The return path already exists (CLI-63, `?next=` or the current address, checked by `safeNext`): after the login the person is back on the guide step. No new parameter.

## Not changing
- No new setting.
