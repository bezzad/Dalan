## ADDED Requirements

### Requirement: CLI-178 Linux workload startup
The site and bot guides SHALL cover startup without login in Persian and English. The site guide SHALL distinguish Agent readiness from the local application's startup and the result of a request from another device. Docker and Kiri instructions SHALL distinguish the container restart policy from engine startup. The console guide SHALL refer to the same Agent readiness instructions.

## MODIFIED Requirements

### Requirement: CLI-148 A token or key fills every command after it
A token or key SHALL be masked in interactive commands that use it, and SHALL stay in memory when following the corresponding guide from a bot's page. The bot service setup SHALL accept the token through a hidden prompt into a private file, and SHALL reference the file from the unit. It SHALL display no token in the service commands or status. The startup command SHALL follow the chosen library.
