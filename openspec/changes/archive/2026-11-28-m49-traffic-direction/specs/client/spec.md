## ADDED Requirements

### Requirement: CLI-107 The traffic pictures show the way
Every line of a plan's traffic picture SHALL be dashed, and its dashes SHALL move the way a request goes: down from the visitors into Dalan, out from the middle of the fork to each branch, and down to the app on the computer. A small arrow at the end of each line SHALL point the same way. With `prefers-reduced-motion` the lines SHALL stand still.

#### Scenario: The way of the traffic
- **WHEN** the home page opens in English or in Persian
- **THEN** every line of the plan pictures moves down, the left half of each fork moves left and the right half moves right

#### Scenario: Reduced motion
- **GIVEN** the system asks for reduced motion
- **WHEN** the home page opens
- **THEN** no line of the plan pictures moves
