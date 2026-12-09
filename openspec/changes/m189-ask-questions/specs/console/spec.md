## ADDED Requirements

### Requirement: CON-132 The model's questions
When Claude asks the owner through its `AskUserQuestion` tool (1 to 4 questions, each with a header, 2 to 4 options with a label and a description, and `multiSelect`), the console SHALL NOT show Allow and Deny. It SHALL send the page a `question` event, show a question card in the chat and open a question form in a `dialog.modal`: per question its header as a chip, the question, the options (radio, or check boxes when `multiSelect`) each with its description, and Other with a text box. Send SHALL answer the tool with `behavior: allow` and `updatedInput` = the questions plus `answers` (question text → the chosen label; several labels joined with ", "; the typed text for Other); Cancel SHALL deny it with a message that the owner did not answer. Closing the form without Cancel keeps the question waiting; the card opens it again. A page that opens later SHALL see a waiting question again.

#### Scenario: One answer and many
- **GIVEN** Claude asks "Which colour?" (one) and "Which sizes?" (many)
- **WHEN** the owner picks "Green", then "S" and "M", and presses Send
- **THEN** Claude's tool is allowed with `answers` `{"Which colour?": "Green", "Which sizes?": "S, M"}` and the card says it was answered

#### Scenario: Other
- **WHEN** the owner picks Other and types "Teal"
- **THEN** the answer of that question is "Teal"

#### Scenario: Cancel
- **WHEN** the owner presses Cancel
- **THEN** the tool is denied with a message that the owner did not answer, and the card says so

#### Scenario: Only real answers
- **WHEN** a page sends answers for a question Claude did not ask, or an empty answer
- **THEN** the console drops that answer, and Send stays disabled on the page until every question has an answer

#### Scenario: Codex
- **GIVEN** a Codex turn (`codex exec`)
- **THEN** there is no question to show: Codex does not ask the owner during a turn
