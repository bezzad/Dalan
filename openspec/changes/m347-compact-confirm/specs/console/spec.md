## ADDED Requirements

### Requirement: CON-417 The summary question says its cost
Before a manual summary (the Summarize and clear button of CON-272, or `/compact` typed in a Codex chat, CON-315) the
console SHALL ask in its own box, never the browser's. The box SHALL say that the chat's text is replaced by a summary,
that the earlier messages cannot be brought back into the model's memory, that making the summary spends the account's
usage limit because the whole context is read once more, and the current context size in tokens, or that the size is
unknown. It SHALL show no price. Cancel SHALL be first and focused, and the summary button SHALL be red. Nothing SHALL
be sent until the summary button is pressed. `/compact` typed in a Claude chat stays Claude's own command and asks
nothing.

#### Scenario: A tap by mistake
- **GIVEN** an open Claude chat with 50,000 tokens of context
- **WHEN** the owner taps Summarize and clear
- **THEN** the box shows the effect, the cost and "50k" tokens, with Cancel focused
- **AND** Enter, Escape or Cancel closes it and nothing is sent

#### Scenario: Unknown size
- **GIVEN** a Codex chat, which has no context size
- **WHEN** the owner taps Summarize and clear
- **THEN** the box says the context size is unknown
