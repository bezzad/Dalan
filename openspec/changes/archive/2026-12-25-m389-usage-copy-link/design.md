## Decisions

- Installed is `display-mode: standalone` or iOS's `navigator.standalone`, on every system. `display-mode: fullscreen` does not count: a normal tab in full screen matches it too.
- The note names Safari only on an iPhone or iPad (an iPad says it is a Mac with a touch screen). Elsewhere it says "your browser".
- The address is the setting `usage_page_claude` as it is, so a changed address is copied too.
- `copyText()` already tries the old way of copying when the clipboard refuses. Only when both fail does the address show: selected, left to right, one tap selects all of it. The usage refresh waits while it has the focus, so the selection stays.

## Risks / Trade-offs

- That the app's own browser caused the refusal is likely, not proven. No real iPhone was tried.
