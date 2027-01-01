# Changelog

## 0.2.0 — Stable

- First stable hardware release, based on the maintainer-accepted RC.1 without functional changes.
- Six LV 4.70 modes, bilingual desktop and scoreboards, durable results, CSV and recovery copies.
- Stable version and update channel; release CI verifies upgrades from checksum-pinned RC.1 packages.
- Known limitations remain documented; Windows packages are unsigned and long-duration competition testing is deferred.

## 0.2.0-rc.1 — Release candidate (pre-release)

- Add localized Linux serial permission/busy guidance and a link to the installation guide.
- Drain accepted serial data across delayed disconnect/close; prevent conflicting relay result highlighting, limit running estimates without changing exact captures.
- Add explicit complete/partial CSV status, atomic export and protection for application-owned data.
- Preserve validated rolling and seven dated local recovery copies; manual recovery documented without changing history schema 4.
- Enforce NuGet locks including Windows single-file publish, pin SDK and Actions, and test upgrades from checksum-pinned Beta.2 packages.
- Prior focused physical regression and native distribution acceptance recorded; physical competition endurance, native Linux upgrades, Windows signing and peripheral research remain deferred/open. No new physical RC test claimed.

## 0.2.0-beta.2 — Desktop usability (pre-release)

- Display application version from assembly metadata in the navigation header; remove stale alpha text ([#69](https://github.com/pataho/FireTime/issues/69)).
- Apply shared, theme-aware dropdown styling to all desktop selectors, preserving compact pagination and native selection behavior ([#70](https://github.com/pataho/FireTime/issues/70)).
- Add focused version and selector regression checks; verify upgrades from checksum-pinned Beta.1 packages in CI.
- Keep timing behavior and history schema unchanged.

## 0.2.0-beta.1 — Reliability and field validation (pre-release)

- Feature freeze: correct data-integrity and reliability defects without adding timing modes or devices.
- Drain accepted serial events before disconnect or shutdown to preserve complete captures.
- Protect unreadable settings/results and prevent accidental CSV/TXT export over application data.
- Add mixed-mode endurance regression and direct/transitive dependency audit; hardware and desktop acceptance remain pending.
- Preserve completed independent lanes on an explicit reset as a partial attempt; unfinished lanes are not exported or recalled. Migrate results to schema 4.
- Confirm deletion of individual grouped attempts in active and archived history without reusing deleted attempt numbers.
- Improve result colors, temporary status messages, mode-aware virtual display names/settings and LV 4.70 synchronization guidance.
- Expire successful CSV/TXT export notices without rebuilding the result list; retain errors. Collapse empty export and history-action notices to remove excess spacing in Results and Diagnostics.
- Bound result history rendering to 25 attempts per page, with compact numbered navigation, direct jumps for long histories (scrollable selector capped at 200 logical pixels), wrapping controls and full-session exports; retain synchronous durable saves.
- Keep the last completed capture visible on the dashboard and compatible virtual displays after disconnect, explicitly marked as disconnected. Clear the display-only snapshot on a new connection.
- Decode four observed transient switching-target configuration pairs without inventing meanings for unclassified bytes.
- Assemble and checksum all five release assets in candidate CI; publish only from an explicitly titled approved merge to main. Physical post-fix retest remains pending.

## 0.2.0-alpha.6 — Localization and desktop regression checks

- Add headless desktop regression checks for all six simulation modes, Czech/English, light/dark themes, dashboard, scoreboards, results, diagnostics, and language persistence during a running attempt.

- Add Czech/English localization with a persistent language selector in Settings. The selected language takes effect on the next launch without interrupting an active session.
- Localize desktop views, dialogs, virtual displays, diagnostic descriptions and TXT exports; preserve original HEX, stored results, user labels and the established Czech CSV contract.
- Add localization and preference regression checks. Maintainer completed a manual Alpha.6 check, including virtual displays on a 4K monitor (2026-12-30). Detailed physical and desktop acceptance continues in beta.1.
- Document code signing and privacy policy; Windows packages remain unsigned.

## 0.2.0-alpha.5 — Multi-mode timing and results

- Separate the common timing topology and profile capabilities from LV wire decoding; support typed absolute-side results and reject incompatible modes or out-of-range data.
- Introduce version-aware receive profiles and typed protocol messages; LV 4.70 remains the only registered device. Unknown profiles cannot connect.
- Simulate all six timing modes with scheduled independent captures, and store the device profile ID and model name with new completed results and CSV exports. Older results retain unknown model metadata.
- Allow editing or clearing a completed attempt label in active and archived results using a compact pencil action, without changing captured times. Live edits are committed atomically before updating the view.
- Preserve settings scroll position when changing application preferences and restoring switch focus.
- Show result time followed by date; display individual running lane times and avoid assuming a timing mode before synchronization.
- Add an optional dashboard field for a local team or attempt label, captured at start and preserved in completed results and CSV. Disabled by default; up to 80 characters.

- Support LV 4.70 one-, two-, three- and four-lane relay measurements and two simultaneous attacks from the verified 2026-12-29 captures.
- Add mode-aware dashboard and virtual displays, independent attack-side tracking, and one complete history record per start.
- Migrate older history archives to schema 3 and export individual lanes with mode and rank; relay LP/PP cells remain blank.
- Add exact capture regression cases, split-frame coverage and interrupted/invalid measurement checks. Physical UI acceptance is still pending.

## 0.2.0-alpha.4 — Update channels and single-file Windows installer

- Make the original project URL clickable in About and simplify the displayed license label (license terms unchanged).
- Publish the Windows installer with the official self-contained .NET single-file deployment: actual `FireTime.exe` at the installation root, separate `licenses/` directory, and scoped migrations from older layouts. Portable ZIP and Linux packages retain their layouts.
- Add a manual update availability check in Settings > About, including a persistent Release/Pre-release channel, prerelease-aware semantic version comparison and a link to the published release. No automatic checks or installation.
- Update Avalonia to 12.2.2 and migrate the obsolete text box API.
- Update System.IO.Ports to 11.0.1; retain .NET 10 and update the audited dependency licenses for both upgrades.

## 0.2.0-alpha.3 — Modern desktop and protocol clarification

- Modernize desktop navigation with outline icons and an active-page marker, unify button styles and action icons, use switches for local preferences, and distinguish destructive confirmations.
- Simplify result copy controls while preserving selection and automatic refresh; use a full-width segmented header for independent display settings.
- Document the LV 4.70 protocol corrections and serial settings confirmed by Libor Valeš, with attribution and permission. Correct the read-only final-time flashing setting (A3 No / A4 Yes).
- Tolerate only the observed unintended FF/F2/F4 target-time values in valid configuration, show the current byte as unknown and log the anomaly without blocking measurement; clear when valid AC/AE returns or configuration is invalidated. No new lane-mode support or transmission.
- Include FireTime and resolved dependency license notices in portable and installed distributions.
- CI maintenance: upgrade official GitHub Actions to Node.js 24 using major tags.

## 0.2.0-alpha.2 — Display label style

- Choose timer-controlled L/P/C labels or classic FireTime side names (LEVÝ PROUD / PRAVÝ PROUD) independently for each virtual display kind. Changes apply immediately to open displays and persist locally; existing preferences default to timer-controlled labels. Hidden labels remain hidden. Timing and stored results are unchanged.

## 0.2.0-alpha.1 — Hardware alpha

- Passive LV 4.70 serial connection with port selection and configuration-based synchronization.
- Separate live and simulated sessions; serial framing and countdown expiration regression checks.
- Match the physical preparation display (configured duration minus one second).
- Highlight the dashboard preparation card in yellow below 30 seconds until the timer ends or resets preparation.
- Decode both physical lanes in one-attack mode (IDs 00–05): track first side and selected lane, assign final time to the opposite side, and show lane in dashboard/history.
- Malformed or inconsistent results no longer clear valid device configuration or disconnect the session.
- Show all four target states grouped by physical lane; decode the D0–DF error mask and name failed targets in diagnostics.
- Persist local port/version, theme, diagnostics and normal window geometry (last display placement per kind); never auto-connect or auto-open scoreboards.
- Versioned Windows per-user installer and universal Debian 12/13 and Ubuntu 22.04/24.04/26.04 LTS amd64 package, with preference cleanup on uninstall and automated installation lifecycle checks.
- Export completed live or simulated attempts as Czech spreadsheet-compatible CSV (UTF-8, semicolons, exact three-decimal times).
- Export the opt-in diagnostic buffer as UTF-8 text with timestamps and HEX; omit OS error details.
- Detect enumerated serial adapter removal after two consecutive checks; invalidate incomplete live state, preserve completed attempts and guide manual resynchronization. No heartbeat or automatic reconnect assumption.
- Automatically persist completed live results in an atomic local archive, restore history on launch, warn on save errors and protect against closing with unsaved results. Simulation stays in memory; uninstall preserves results.
- Choose a connected monitor for each new virtual display, or reuse its saved placement; account for per-monitor scaling.
- Persist independent virtual display options per kind: labels, branding, ordinary phase, fullscreen controls and combined layout. Required simulation and safety status remain visible.
- Add an About section with actual assembly version/build, supported timer, OS and runtime.
- Select and copy displayed timing values, history, diagnostic text, device settings and application details with Ctrl+C. Keep log/history selection stable during incoming traffic.
- Select and copy a complete result card across all three lines (attempt, lane, timestamp, both currents and final result), retaining green result styling.
- Clear the current result history only after confirmation and successful durable write; reset numbering for future attempts without transmitting or synthesizing a timer reset.
- Create named competition or training sessions, archive previous nonempty live results, browse and export archives, and migrate existing result files without discarding history.
- Delete a selected archived competition or training with explicit confirmation; preserve the active and other archived sessions.
- Decode all four remaining observed LV 4.70 configuration settings (target LED count, final-time flash (originally mislabeled; corrected in alpha.3), external display info and bottom-row time); accept their alternate values without dropping synchronization. Virtual labels follow Info display; physical external display validation and bottom-row layout remain pending.
- Keep the selected diagnostic log snapshot and scroll position stable across window activation changes; resume live presentation with Refresh without pausing serial capture.
- Clamp PC-derived running display at 999.999 s without creating a result.
- Persistent red warning for unrecognized communication; recognizable time frames before synchronization do not trigger it.
- A5 recalls the last captured complete attempt without duplicating history; AA clears the display.
- Quick listening from the dashboard using saved timer model and serial port.
- Owner confirmed diagnostic focus/scroll fix and A5 recall; remaining hardware and physical desktop installation acceptance is pending. No transmit support.

## 0.1.0 — Desktop preview (pre-release)

- First Czech Avalonia desktop dashboard for Windows and Linux.
- Replay of captured LV 4.70 one-attack data with preparation, start indicator, running times, and captured results.
- Decisive result highlighted in the dashboard and scoreboards; greater current time wins within an attack.
- Independent LP, PP and combined fullscreen scoreboard windows.
- In-memory attempt history, read-only simulated device settings, target states, opt-in diagnostics, and light/dark appearance.
- Windows x64 and Linux x64 portable self-contained archives built after regression checks.

This release contains no serial I/O and cannot measure real competitions. Actual hardware, Debian and mixed-DPI verification, installation packages, persistence, additional lane-mode mappings, and integrations remain future work.


