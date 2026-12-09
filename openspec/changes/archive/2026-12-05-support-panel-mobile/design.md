# Design

## Context

The old panel uses a small native dialog and a separate search input. Guide buttons navigate away and lose the draft.

## Decisions

- Reuse the round control and chat icon. Keep the launcher and panel at the inline end, with the safe-area inset for that side.
- Use a viewport-sized dialog with a dedicated scrim and an independently scrolling panel. Lock body scrolling and keep the composer inside the visible viewport.
- Use the message as the search query. Show answers from local FAQs and setup steps. Verify guest details in the panel and continue with the same API.
- Keep cursor-based API requests. Load all message pages automatically for the selected topic and fetch additional topic cards as the list scrolls into view.
