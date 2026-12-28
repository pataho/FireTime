# Desktop preview validation

Target version: 0.1.0-alpha.1; target device LV 4.70. This is a simulation-only implementation, pending compilation and manual validation. Do not treat it as a stable release.

## Automated checks (Windows and Linux)
- Build the Desktop project and run both standalone regression projects (README commands).
- CI publishes self-contained preview artifacts only after checks pass. These are portable build outputs, not installers.

## Manual acceptance — pending
- Launch on Windows and Debian, verify the simulation banner and no serial port access.
- Start simulation: preparation, start, PP 6.808 s, LP 12.814 s; completed history once; reset clears current times but retains history.
- Reset during preparation or measurement: no incomplete result in history. Try repeated attempts.
- Show a target error and restore both targets; check labels. Verify configuration displays 3:00, one attack, switching targets No, target time Yes.
- Enable diagnostics, verify HEX including 5A3A and BA frames; disable it and verify navigation is hidden.
- Resize at 720, 1040, and 1920 logical pixels; test 100%, 150%, 200% DPI, 4K native resolution. Check keyboard navigation and Czech text.
- Switch light/dark theme; open LP, PP and combined scoreboards on different monitors; check all update together and scale, F11/Escape return to previous size, main close closes displays.
- Close and reopen: no persistent demo history or preferences are expected yet.

## Known limitations
No hardware connection, serial stream parser, live elapsed estimate, multi-lane result mapping, official results, settings writes, persistence, monitor selection or installer. The replay is intentionally accelerated; only recorded result bytes supply its final times.
