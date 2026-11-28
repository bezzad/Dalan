# m53: the login card after ngrok

## Why
The owner (2026-11-28, a screenshot of ngrok's login): the login page has poor type and spacing. Be like it: a theme a
new visitor can change, minimal clean buttons, the same space between buttons and boxes. Its principles only, never
its brand or words.

## What changes
- CLI-112 (new): the gate and the name above one bordered card; a label over each box with the same space; the
  password box with an eye to show or hide it and "Forgot password?" at the label's end (opens the SMS login); one solid
  primary button; "or" on a line; the other ways as equal full-width outline buttons; a footer row "No account yet?
  Sign up with your mobile number" (opens the SMS login); language and theme in the top corner at the end side.
- CLI-62 and CLI-36 stay: password form first, then the other ways in their order.
- docs/UI.md: the "Login screen" part says so.
- Only the client; no server change and no new setting.
