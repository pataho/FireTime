# Desktop preview validation

Target version: 0.2.0-alpha.1; target device LV 4.70. Initial receive-only hardware alpha, pending hands-on validation. Do not treat it as a stable release.

## Automated checks (Windows and Linux)
- Build the Desktop project and run both standalone regression projects (README commands).
- CI publishes self-contained preview artifacts only after checks pass. These are portable build outputs, not installers.

## Owner feedback on 0.1.0-alpha.1
- Windows launch, simulation, window resize, light theme, result history and combined display were confirmed by the owner (2026-12-28). The new timing behavior below still needs manual validation.

## Manual acceptance — pending
- Launch on Windows and Debian, select Simulace in Nastavení, verify the simulation banner and no serial port access.
- Start simulation: preparation counts down from 2:59 (configured 3:00), simulated start after five seconds, yellow START for 1.2 seconds, both estimated times increase, PP 6.808 s freezes first and LP continues until 12.814 s; completed history once; reset clears current times but retains history. Check all open displays show the same state. Owner preference: clean digits without approximation symbols or estimate disclaimers; running and captured times remain visually distinct.
- For a completed one-attack pair, only the card with the greater captured time has a green background in the dashboard and scoreboards; both on a tie. No green background after just one captured result, or after reset. History shows the greater time. Independent lanes should highlight each lane's own result, and two attacks should compare within each attack; their wire mappings are not yet verified.
- Export completed results to CSV; open in a Czech spreadsheet and check exact millisecond values, lane, ISO timestamp and live/simulation source. Cancel and test a write failure; verify no change to history.
- Reset during preparation or measurement: no incomplete result in history. Try repeated attempts.
- Show target errors on both lanes and restore all four targets; check labels. Verify configuration displays 3:00, one attack, switching targets No, target time Yes.
- Enable diagnostics, verify HEX including 5A3A and BA frames; export TXT, compare chronological HEX and full timestamps, verify OS exception paths are excluded, then disable diagnostics and verify navigation is hidden.
- Resize at 720, 1040, and 1920 logical pixels; test 100%, 150%, 200% DPI, 4K native resolution. Check keyboard navigation and Czech text.
- Switch light/dark theme; open LP, PP and combined scoreboards on different monitors; check all update together and scale, F11/Escape return to previous size, main close closes displays.
- Close and reopen: selected serial port, device version, light/dark theme, diagnostic visibility and main window bounds are restored. An unavailable saved port is remembered but not selected until found; no automatic serial connection. Open each display kind manually and verify the last position/size is restored. Choose an explicit secondary monitor including negative coordinates and mixed DPI; the new window must be centered there and F11 must fill that monitor. Disconnect an external monitor and confirm restored windows remain on a present screen. Fullscreen is not restored automatically; live history survives restart; simulated history does not. Test a read-only archive location and verify a warning, CSV rescue and explicit confirmation before closing with unsaved results. A malformed settings file must not crash or be overwritten.

## Hardware acceptance — pending
- Start with timer powered off, close original software/sniffer, select COM10 and LV 4.70, start listening. Verify waiting state before power-on, then check settings and connected state after observed configuration burst. If not recognized, enable Diagnostics and capture all received frames.
- Owner observed countdown display starts at configured duration minus one second, and the L1-first capture BA 00 00 40 73 (4.073 s) previously invalidated synchronization. Both first-side orders on lanes 1 and 2 have now been captured; final messages are BA 02/05 respectively, not side IDs. Retest updated lane-aware decoding on hardware; check the selected lane, both displayed times, highlight and history. Trigger a target on the other lane after the first to verify the hardware selects one lane. Retest countdown alignment.
- Verify live AA and D0–DF target masks (D4, D8, DC, DF now owner-observed), 55 countdown, AB, both BA results and reset; verify 5-minute expiration sends AA without generating an attempt; compare paired results directly with physical timer.
- Change known configuration parameters, confirm UI updates; unknown fields remain unknown. Unplug the USB-to-serial adapter during a partial attempt: after two absent port enumerations or a driver error, current times must disappear and earlier completed history must remain; reconnect manually and require a fresh configuration. Check reconnect after unplugging, busy port, permission error, close/reopen, device already on, and silence with no heartbeat. The connected badge means a configuration was received, not that power or connection is continuously proven. Last data time is visible. No commands are transmitted, RTS/DTR disabled (driver behavior needs hardware verification).
- Switch to simulation only after disconnect; ensure results and settings are isolated between sources. Test Debian serial permissions and device discovery.

## Known limitations
No automatic reconnect, heartbeat or confirmed compatibility outside the observed startup pattern, multi-lane result mapping, official results, device settings writes, durable results, explicit monitor selection or installer. The demo starts measurement early (five seconds into preparation) rather than waiting three minutes; captured result events follow their recorded elapsed times. Estimates are PC-based, not official; countdown expiration never starts measurement by itself. Only captured result bytes supply the final times.

## CI checkout troubleshooting

The existing Actions logs report a 64-character commit ID and fail in `git fetch` with `couldn't find remote ref` before .NET is installed. This is consistent with the SHA-256 initialization issue reported upstream in [actions/checkout#1843](https://github.com/actions/checkout/issues/1843). CI now selects the Git object format from the workflow commit hash length, passes it only to checkout, disables credential persistence, and checks that HEAD is exactly GITHUB_SHA. The local SHA-1/SHA-256 exact-commit fetch smoke test passed; hosted runner behavior remains to be verified. No switch to a mutable branch ref or authentication permission change is required.

The subsequent hosted Windows and Ubuntu builds both passed checkout, verified the exact revision, and installed .NET 10. The next failure was the SDK's GitHub SourceLink rejecting a 64-character SourceRoot.RevisionId. As an interim compatibility measure, implicit SourceLink and Git queries are disabled repository-wide (see [dotnet/sourcelink#1097](https://github.com/dotnet/sourcelink/issues/1097)); CI explicitly supplies GITHUB_SHA as SourceRevisionId. PDB source-server mapping is not generated. Re-enable SourceLink when SHA-256 support is verified. Both hosted jobs subsequently built and published alpha.1 preview artifacts successfully; the final alpha.2 simulation commit subsequently passed both hosted CI jobs. Manual validation remains as listed.
