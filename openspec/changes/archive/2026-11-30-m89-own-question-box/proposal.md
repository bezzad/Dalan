# m89: Dalan's own question box

## Why
The owner (2026-11-30, a screenshot of `/guide/bot`): "New token" asked in the browser's own box, "dalanet.ir says
… Cancel / OK", in the browser's look and not Dalan's. This is an enterprise app. Every step with no way back (16
questions: new token, delete bot, chat, app, key, backup, account, suspend, restore, risky setting, ...) and a bot's
`show_alert` answer used the browser's `confirm()` or `alert()`.

## What changes
- CLI-143: every question and message is Dalan's own `dialog.modal` (docs/UI.md), in the page's language: the text,
  then Cancel and the step's own word ("Delete", "New token"; red for a step that removes something). Cancel has the
  focus; Esc, a press outside and a new screen answer no. A bot's `show_alert` answer shows in the same box with Close.
- Client: `client/src/ask.ts` (`ask`, `tell`); the 19 calls of `confirm()` and `alert()` use it.
- New text: `goOn` ("Continue", "ادامه") for a question with no own word (risky setting, Dalan login off).
- No new setting.
