# Onboarding

## Purpose

Help a developer resume an unfinished setup step with instructions for the state of their app.

## ADDED Requirements

### Requirement: ONB-01 Resume actual setup progress

For the owner of an app with a known unfinished setup step, the dashboard SHALL show a resume action and a relevant guide. The step SHALL come from first-party app setup, publish or failure state. A page visit or time spent on a page SHALL NOT by itself mark a step unfinished. The action SHALL disappear once the step is complete.

#### Scenario: First publish pending
- **WHEN** an owner has created a site that has never been published
- **THEN** the dashboard links to its pending setup step and guide

#### Scenario: Page visit alone
- **WHEN** an account browses a setup screen without starting a step
- **THEN** there is no unfinished state or reminder candidate

### Requirement: ONB-02 One follow-up email for opted-in users

If the reminder setting is on, a step stays unfinished beyond the configured delay and the owner opted in and has a verified email, Dalan SHALL send at most one follow-up per app and step occurrence. The email SHALL link to the exact step and offer a way to stop future reminders. Dalan SHALL recheck state and preferences before sending.

#### Scenario: Resume by email
- **WHEN** an eligible owner leaves a real setup step unfinished past the delay
- **THEN** one email from Dalan links to that authorized step and its guide

#### Scenario: Ineligible before delivery
- **WHEN** the owner completes the step, opts out, or loses their verified email before send
- **THEN** no email goes out
