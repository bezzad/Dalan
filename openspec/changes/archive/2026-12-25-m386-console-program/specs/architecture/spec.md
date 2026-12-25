## ADDED Requirements

### Requirement: ARC-07 The console stands alone
The console's code (`agent/Dalan.Agent/Console` and `agent/Dalan.Console`) SHALL name nothing of the agent, SHALL reference no project and no package, and its project SHALL take no file from outside these two folders. The agent SHALL name the console's code only in `agent/Dalan.Agent/ConsoleEntry.cs`. No server project SHALL reference the console.

#### Scenario: The agent calls the console
- **WHEN** an agent file other than `ConsoleEntry.cs` names `WebConsole`
- **THEN** the architecture test fails

#### Scenario: The console uses the agent or the site's styles
- **WHEN** a console file names `Dalan.Agent`, or its project takes `ui/tokens.css`
- **THEN** the architecture test fails
