# Verify Linux boot readiness

The Agent installer currently reports success even when systemd cannot start the user's manager at boot. Site and bot owners also need to verify the local workload and its public behavior after reboot.

Use the existing systemd user unit and saved configuration. Report the Agent's current activity, persistent enablement and linger separately. Update both guide languages for the workload, secrets and container engine dependencies.
