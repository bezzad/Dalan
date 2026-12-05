# Design

## Context

The old panel uses a small native dialog and a separate search input. Guide buttons navigate away and lose the draft.

## Decisions

- Reuse the round control and chat icon. Keep it in the right safe area in both directions.
- Use a viewport-sized dialog with a dedicated scrim and an independently scrolling panel. Lock body scrolling and keep the composer inside the visible viewport.
- Use the message as the search query. Show answers from local FAQs and setup steps. Verify guest details in the panel and continue with the same API.
