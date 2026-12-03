## ADDED Requirements

### Requirement: CLI-174 Note and status boxes have room and a small button after the sentence
A box that warns, explains or shows a live status (`.waiting`, `.console-have`, `.card.problems`) SHALL keep at least 5px from every element that is neither inside it nor around it, on a computer and on a phone, in both languages. Its sentence SHALL be whole, and its one action SHALL be a small (32px) button after the sentence, never inside it: at the end side on a computer, under the text on a phone. `docs/UI.md` "Note and status boxes" SHALL hold the rule.

#### Scenario: A console that is on
- **GIVEN** a builder whose console "terminal" is online, on an iPhone
- **WHEN** `/guide/console` opens
- **THEN** the box says the console is "terminal" and that it is on now, the small "Open console" button is under the sentence, and the box is at least 5px above the number of step 1

#### Scenario: A new box that touches
- **GIVEN** a change that puts a status box right on a step number
- **WHEN** CI runs the browser tests
- **THEN** `boxes.spec.ts` fails and names the box and what it touches
