# architecture Specification

## Purpose
Keeps the code clean as it grows: each service is independent, talks to others only through contracts, and the relay core never depends on Telegram or the web layer.

## Requirements

### Requirement: ARC-01 Services depend only on contracts
A service SHALL NOT reference another service's implementation. It MAY reference other services' `.Contracts` only.

#### Scenario: Service references another service
- **WHEN** a service project references another service's implementation project
- **THEN** the architecture tests fail

### Requirement: ARC-02 Contracts stay pure
A `.Contracts` project SHALL contain only interfaces and data types and SHALL NOT reference any service implementation, plugin or the host.

#### Scenario: Contracts reference an implementation
- **WHEN** a `.Contracts` project references an implementation, plugin or host project
- **THEN** the architecture tests fail

### Requirement: ARC-03 Relay core does not know Telegram
The Relay service and its contracts SHALL NOT reference the Telegram adapter, and SHALL NOT contain the word "Telegram" in any type or namespace name.

#### Scenario: Relay mentions Telegram
- **WHEN** a type in Relay or Relay contracts references the Telegram adapter or has "Telegram" in its name
- **THEN** the architecture tests fail

### Requirement: ARC-04 Plugins use contracts only
The Telegram adapter SHALL reference only `.Contracts` projects and the ASP.NET Core framework, not any service implementation.

#### Scenario: Adapter references a service implementation
- **WHEN** the Telegram adapter references a service implementation project
- **THEN** the architecture tests fail

### Requirement: ARC-05 Only the host wires everything
Only the host project SHALL reference service implementations and plugins.

#### Scenario: A non-host project wires services
- **WHEN** any project other than the host references two or more service implementations or a plugin
- **THEN** the architecture tests fail

### Requirement: ARC-06 The agent stands alone
The agent project (`agent/Dalan.Agent`) SHALL reference no other project and no package: only the .NET base library. No server project SHALL reference it.

#### Scenario: Agent with a project reference
- **WHEN** the agent project references a Dalan project or a package
- **THEN** the architecture test fails

### Requirement: ARC-07 The console stands alone
The console's code (`agent/Dalan.Agent/Console` and `agent/Dalan.Console`) SHALL name nothing of the agent, SHALL reference no project and no package, and its project SHALL take no file from outside these two folders. The agent SHALL name the console's code only in `agent/Dalan.Agent/ConsoleEntry.cs`. No server project SHALL reference the console.

#### Scenario: The agent calls the console
- **WHEN** an agent file other than `ConsoleEntry.cs` names `WebConsole`
- **THEN** the architecture test fails

#### Scenario: The console uses the agent or the site's styles
- **WHEN** a console file names `Dalan.Agent`, or its project takes `ui/tokens.css`
- **THEN** the architecture test fails
