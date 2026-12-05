## ADDED Requirements

### Requirement: AGT-34 Linux boot readiness
The ordinary installer SHALL install the Agent executable separately from initial service setup. On Linux, service installation SHALL reuse one persistent systemd user unit and preserve saved state. It SHALL refuse root. Service installation and the local service status command SHALL report boot readiness only after verifying that the unit is active, persistently enabled and the user's linger is enabled. If linger is missing or cannot be verified, they SHALL return failure, print the admin command separately and show how to recheck. The general status command SHALL identify remote site statuses as tunnel connection statuses.
