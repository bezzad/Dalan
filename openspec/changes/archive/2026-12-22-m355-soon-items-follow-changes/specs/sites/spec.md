## ADDED Requirements

### Requirement: SITE-67 A local MCP server works on a site
An MCP server with the Streamable HTTP transport on the home computer SHALL work for an MCP client at the site's public address, over WebSocket and over long polling, with and without an MCP session: `initialize`, `tools/list` and `tools/call`. A streamed tool answer SHALL reach the client while the tool still runs.

#### Scenario: Connect and list
- **GIVEN** an MCP server on the home computer behind the agent as `mysite`
- **WHEN** an MCP client connects to `https://mysite.<sites domain>/mcp` and asks for the tools
- **THEN** it gets the server's name and its tools

#### Scenario: Streamed tool answer
- **GIVEN** a tool that reports progress and then waits
- **WHEN** the client calls it
- **THEN** the client gets the progress while the tool still waits, and then the result
