# Desktop hardware alpha validation

Target version: 0.2.0 stable; target device LV 4.70. Historical checklists below retain their original evidence and pending scenarios.

## Automated checks (Windows and Linux)
- Build the Desktop project and run both standalone regression projects (README commands).
- CI builds portable artifacts and installers and runs Windows and Linux package lifecycle checks. Approved release jobs publish only after checks pass. The alpha.1 and alpha.2 releases were published with five assets each. Alpha.3 passed the final PR build, regression and package checks on Windows and Linux, including the five Debian/Ubuntu container targets ([CI run](https://github.com/pataho/FireTime/actions/runs/52489169961)). The [main release workflow](https://github.com/pataho/FireTime/actions/runs/52490089271) also completed successfully; [alpha.3](https://github.com/pataho/FireTime/releases/tag/v0.2.0-alpha.3) has five published assets. Alpha.4 passed the complete Windows/Linux CI on the integrated development branch ([run 52615663993](https://github.com/pataho/FireTime/actions/runs/52615663993)), including the single-file installer and all five Linux container targets. This confirms automated packaging, not exhaustive physical desktop or hardware acceptance.

## Owner feedback on the initial desktop preview
- Windows launch, simulation, window resize, light theme, result history and combined display were confirmed by the owner (2026-12-28). The new timing behavior below still needs manual validation.

## Manual acceptance — pending
- Launch on Windows and Debian, select Simulace in Nastavení, verify the simulation banner and no serial port access.
- Select each of the six modes in the demonstration control. Start, verify the selector is disabled while preparing/running, and observe individual times freeze in completion order. Change mode after completion, verify earlier simulation history remains and virtual displays adapt. Reset midway, verify pending captures are canceled. Simulation never writes live history.
- Start one-attack simulation: preparation counts down from 2:59 (configured 3:00), simulated start after five seconds, yellow START for 1.2 seconds, both estimated times increase, PP 6.808 s freezes first and LP continues until 12.814 s; completed history once; reset clears current times but retains history. Check all open displays show the same state. Owner preference: clean digits without approximation symbols or estimate disclaimers; running and captured times remain visually distinct.
- For a completed one-attack pair, only the card with the greater captured time has a green background in the dashboard and scoreboards; both on a tie. No green background after just one captured result, or after reset. History shows the greater time. Independent lanes should highlight each lane's own result, and two attacks should compare within each attack; their wire mappings were captured on LV 4.70; application acceptance remains pending.
- Export completed results to CSV; open in a Czech spreadsheet and check exact millisecond values, lane, ISO timestamp and live/simulation source. Cancel and test a write failure; verify no change to history.
- In both themes, drag over captured LP/PP times, result history values, preparation time, target status, device settings and About metadata; copy with Ctrl+C and paste in a text editor. For a completed result card, drag across all three lines or click inside and press Ctrl+A, Ctrl+C; verify only that attempt is pasted with line breaks, including both current times and the final result. Verify the final result stays green when unselected. Repeat on each virtual display, including fullscreen. In Diagnostics, select multiple HEX entries across line breaks while new messages arrive, copy, then click Refresh and check queued messages appear. After selecting text halfway down a long diagnostic log, switch to another application or virtual display and back (Alt+Tab and mouse), with and without incoming data. Verify the scroll position does not jump, the displayed snapshot remains unchanged until Refresh, Ctrl+C still works on the selected text when focused, and data/capture/export continue. Refresh should retain the previous scroll offset when the new extent permits it. Repeat with keyboard selection, narrow layout and both themes. Verify live timing, serial capture and stored results continue during copy; do not treat running estimates as official results.
- In Settings > About, check the displayed version matches the build/installer, and platform/runtime are accurate. Verify the original project hyperlink opens the GitHub repository and the license label is concise; full legal terms remain in the distribution documents.
- Alpha.4 Windows: install over alpha.3 without uninstalling; verify the application starts via the Start menu, optional desktop shortcut and the actual installation-root `FireTime.exe`; no separate runtime binaries should appear in the installation folder, and legal documents are under `licenses/`. Check cold and warm startup, simulated timing and the real serial port on Windows. The official .NET bundle extracts native libraries into its per-user temporary cache. Check preserved settings, results and any user-created files; then verify clean installation/uninstall. The new directory layout does not apply to the portable archive or Linux package.
- Alpha.4: verify that no request is sent on launch or when opening Settings. Select Release or Pre-release in **Aktualizační kanál**; changing it clears the previous result/link without a network request. Verify the default follows the installed build until explicitly chosen, and the chosen channel survives restart. Release shows only stable tags even on alpha builds; Pre-release includes both stable and alpha/beta/RC tags even on stable builds. If no stable release exists, Release reports no published version. Click **Zkontrolovat aktualizace**; while checking, both the button and channel selector are disabled and timing remains responsive. With the current development build newer than the published release, confirm no downgrade is offered. On a test build with an older informational version, verify the newer version and GitHub release page button, including alpha releases. Disconnect the network and retry; confirm a readable error within the bounded timeout and that serial reception, history and displays remain unaffected. Switch pages/themes or resize during a check and confirm the result is retained; close during a check without errors. Test the browser link on Windows and Linux. Automated Core checks use fake HTTP responses; real network, browser and GUI behavior require manual acceptance.
- In both themes, verify the dashboard preparation card remains normal at 0:30, turns yellow at 0:29, stays legible at 0:00, and returns to normal after physical start or reset.
- In Results, use the pencil icon at the top right of a completed attempt card (no additional row, all result text remains selectable), edit the label, cancel an edit, remove a label, and edit a past archived result. Test an 80-character label, restart, and CSV export. Check that time, date, lanes, device model and attempt number remain unchanged. Trigger a new measurement while editing and verify changes are blocked until idle. Simulate a write failure and confirm the original label remains. Verify past results can be edited even if the dashboard label field is disabled; the next attempt draft is unaffected and the result view stays at the same scroll position.
- In Results, cancel a history-clear confirmation and verify results remain. Confirm while idle or complete, verify the next attempt is number 1 and cleared live history stays empty after restart. Check that clearing is disabled during preparation/measurement/error, and a failed archive write leaves results intact.
- Create a named competition or training in Results; cancel first, then confirm. Verify the previously active results can be selected in the archive and exported, new attempts start at 1, switching sessions survives restart, and clearing current history does not remove earlier archives. Simulate a failed write and a timer start during the dialog; neither should discard previous results. Simulation does not create durable sessions.
- Select an archived session, cancel the deletion dialog and verify it remains. Confirm deletion and verify only the selected archive disappears (including duplicate names), active results and numbering are unchanged, and deletion survives restart. Test a failed archive write and disabled deletion during preparation/measurement/error.
- Change each of the four external-display settings on LV 4.70 and confirm Settings updates without losing sync. Run an attempt with A7, verify captured results and CSV stay intact. With timer-controlled labels enabled, check virtual display L/P and final C in A6, L/P in A7, and hidden labels remain hidden; actual external display behavior and bottom-row layout remain pending (issue #11).
- Reset during preparation or before any lane finishes: no result. Reset after at least one independent lane finishes: retain only completed lanes, mark missing lanes unfinished, never recall the partial attempt. Repeat reset and start to check duplicates. One-attack mode with only one target must never create a result.
- Show target errors on both lanes and restore all four targets; check labels. Verify configuration displays 3:00, one attack, switching targets No, target time Yes.
- Enable diagnostics, verify HEX including 5A3A and BA frames; export TXT, compare chronological HEX and full timestamps, verify OS exception paths are excluded, then disable diagnostics and verify navigation is hidden.
- Resize at 720, 1040, and 1920 logical pixels; test 100%, 150%, 200% DPI, 4K native resolution. Check keyboard navigation and Czech text.
- Switch light/dark theme; open LP, PP and combined scoreboards on different monitors; check all update together and scale, F11/Escape return to previous size, main close closes displays.
- Close and reopen: selected serial port, device version, light/dark theme, diagnostic visibility and main window bounds are restored. An unavailable saved port is remembered but not selected until found; no automatic serial connection. Open each display kind manually and verify the last position/size is restored. Choose an explicit secondary monitor including negative coordinates and mixed DPI; the new window must be centered there and F11 must fill that monitor. Change options for each display kind while open; verify existing and new displays update, horizontal combined layout scales, and options survive restart. Hide fullscreen controls and escape with F11/Esc. Simulation, START and error/disconnection indicators must remain visible. Disconnect an external monitor and confirm restored windows remain on a present screen. Fullscreen is not restored automatically; live history survives restart; simulated history does not. Test a read-only archive location and verify a warning, CSV rescue and explicit confirmation before closing with unsaved results. A malformed settings file must not crash or be overwritten.

## Desktop control refresh acceptance — partial

The owner approved the refreshed desktop appearance on Windows. The remaining exhaustive visual, keyboard and mixed-DPI checks are pending.

- In dark and light themes, verify each navigation entry has its own icon, only the current page is highlighted, diagnostics is hidden when disabled, and the compact menu wraps at 720 logical pixels without covering the page. Tab/Shift+Tab and Enter/Space must navigate; focus must remain visible and follow the selected item. Test 100%, 150% and 200% scaling.
- Results have no permanent copy hint or refresh action. Copy a complete result with Ctrl+C; while a selected result holds a queued update, verify the refresh action appears below the list without shifting existing cards. Release selection to resume automatic updates or use the conditional refresh. Diagnostics retains its fixed copy/refresh row.
- Check normal, hover, pressed, disabled and keyboard-focus states of primary, secondary, quiet and destructive buttons. Disabled actions must remain unavailable and text/icons legible. Test dashboard listening, simulation, refresh, result export, archive actions and display controls.
- In Display settings, switch among the three equal-width header segments (both, left and right). Verify the header spans the available card width, the selected segment is visually and programmatically identified, Tab/Enter/Space and Left/Right/Home/End work, and changing a switch or the label-style dropdown does not change the selected segment. Changing/resetting one display type must leave the other two unchanged. Test active displays, both themes and narrow layouts.
- Toggle each local setting with mouse and keyboard; verify the switch state, immediate display updates, independent display-kind settings and restart persistence. The diagnostic switch must show/hide the menu entry; changing the theme must update all main-window action colors. Scoreboards remain dark. Device settings remain read-only.
- Open each result-management confirmation and the unsaved-results close warning; verify red destructive action and safe cancellation, Escape, keyboard focus and the existing guards against deletion during measurement or failed writes. Verify all dialog text is visible at high DPI. Owner screenshots and visual approval cover the main changes; exhaustive interactive validation remains pending.

## Display label style acceptance (0.2.0-alpha.2)
- Switch between timer-controlled L/P/C and classic LEVÝ PROUD / PRAVÝ PROUD on each display kind while open; verify immediate updates, independent settings, restart persistence and hidden labels. Existing settings without the new property must retain timer-controlled labels.

## Alpha.4 owner acceptance — 2026-12-29

- The owner confirmed installation and operation of the Windows single-file build with the actual root executable.
- The owner confirmed communication with the physical timing device using this build.
- The owner confirmed switching the Release/Pre-release update channel and persistence after a restart.
- Hosted Windows and Linux CI passed on commit `8c04582767c940b31562a95b09eeeefbea4597e467b4cdd5cfc2e884312f8055` (run 52614425560). The confirmations above do not establish exhaustive GUI, mixed-DPI, network-error or external-display acceptance; the remaining checks below still apply.

## Recent owner feedback (2026-12-28–29)
- Diagnostic selection scroll fix and A5 last-time recall confirmed working by the owner on Windows.
- The owner approved the alpha.3 visual changes, including the full-width virtual-display settings selector. Libor Valeš confirmed the configuration order, A1/A2, A3/A4, AA reset and serial port parameters; FF/F2/F4 remain unexplained. Physical external display and post-fix acceptance are still pending.
- Remaining checks: 999.999 s clamp, unknown-frame warning and recognizable pre-sync BA frames, quick listening with available/missing saved port, recall without cached result and no duplicate history.

## Alpha.5 acceptance — pending

Integrated Windows/Linux [CI run 52719376604](https://github.com/pataho/FireTime/actions/runs/52719376604) passed on commit `ea972bec30e4c670d4291690759e293df31741d9a5b1f5e82ec260a291a4064f`. This includes the six-mode simulator, device-neutral contract and label edit regressions, plus automated package checks. GUI and physical hardware scenarios below are not inferred from CI. Record evidence in issue #20; follow the [release roadmap](roadmap.md) and tracker #39.

- Focused alpha.5 six-mode simulation/hardware, display, label-edit, history/export and actual upgrade smoke checks remain to be recorded as applicable. Retain backups and verify an alpha.4 archive and settings survive the actual upgrade. This hardware pre-release does not assert that every manual acceptance check passed; carry unchecked scenarios into beta.1.
- Exercise all six modes on LV 4.70, including independent running lane times, both simultaneous attacks, reset and A5 recall; compare captured results with the physical timer. Verify remaining combined readiness masks and external displays.
- Before configuration arrives, verify the dashboard does not assume a measurement mode. Verify result timestamps show time followed by date, and optional team/attempt labels persist in history and CSV when enabled. New results show the recorded device model even after switching profiles; legacy results display unknown model and export an empty model field.
- Scroll to application preferences and toggle theme, diagnostics and team/attempt labels using mouse and keyboard; verify scroll remains stable, focus is usable and settings survive restart. Repeat for virtual display preferences and narrow layouts.
- Verify schema-1/2/3 migration to schema 4 and CSV mode/rank fields, including blank LP/PP cells for relay results. Back up archives before downgrade.

## Alpha.6 and beta/RC acceptance

- Alpha.6 (#31): verify Czech/English resources, fallback, persisted language, navigation, dialogs and open displays; switch languages during measurement and verify serial reception and captured data are unchanged. Test both themes, DPI, narrow layouts and CSV compatibility. Document restart behavior if needed.
- Beta.1: complete measurement-critical physical checks below and all remaining applicable #20 scenarios. Repeat data integrity tests on the exact build and real supported desktops, including mixed-DPI displays and serial recovery. Track external LED limitations separately; no guessed behavior.
- RC.1: repeat critical hardware/desktop tests and automated checks against exact candidate; verify clean install, upgrade/uninstall, version/channel, checksums, license notices, supported-device matrix, and documented signing decision. No stable release with unresolved data-integrity or measurement-correctness defects; explicit owner approval required.

## Hardware acceptance — pending
- Compare switching-target toggles with and without the external display attached, recording exact configuration bytes. FF/F2/F4 were unintended per Libor Valeš. Verify exact A1/F4 and A2/FF as enabled and A1/D4 and A2/DF as disabled, including initial synchronization. Verify the yellow current-value warning for unclassified F2, preserved synchronization and recovery after AC/AE. The involvement of the external display is unconfirmed.
- Start with timer powered off, close original software/sniffer, select COM10 and LV 4.70, start listening. Verify waiting state before power-on, then check settings and connected state after observed configuration burst. If not recognized, enable Diagnostics and capture all received frames.
- Owner observed countdown display starts at configured duration minus one second, and the L1-first capture BA 00 00 40 73 (4.073 s) previously invalidated synchronization. Both first-side orders on lanes 1 and 2 have now been captured; final messages are BA 02/05 respectively, not side IDs. Retest updated lane-aware decoding on hardware; check the selected lane, both displayed times, highlight and history. Trigger a target on the other lane after the first to verify the hardware selects one lane. Retest countdown alignment.
- Verify live AA and D0–DF target masks (D4, D8, DC, DF now owner-observed), 55 countdown, AB, both BA results and reset; verify 5-minute expiration sends AA without generating an attempt; compare paired results directly with physical timer.
- Change known configuration parameters, confirm UI updates; unknown fields remain unknown. Unplug the USB-to-serial adapter during a partial attempt: after two absent port enumerations or a driver error, current times must disappear and earlier completed history must remain; reconnect manually and require a fresh configuration. Check reconnect after unplugging, busy port, permission error, close/reopen, device already on, and silence with no heartbeat. The connected badge means a configuration was received, not that power or connection is continuously proven. Last data time is visible. No commands are transmitted, RTS/DTR disabled (driver behavior needs hardware verification).
- Switch to simulation only after disconnect; ensure results and settings are isolated between sources. Test Debian serial permissions and device discovery.

## Known limitations
No automatic reconnect, heartbeat, confirmed compatibility with other firmware, official timing certification or device settings writes. Durable results, explicit monitor selection and installers are implemented; manual acceptance remains pending. The demo starts measurement early (five seconds into preparation) rather than waiting three minutes; captured result events follow their recorded elapsed times. Estimates are PC-based, not official; countdown expiration never starts measurement by itself. Only captured result bytes supply the final times.

## CI checkout troubleshooting

Earlier Actions logs reported a 64-character commit ID and failed in `git fetch` with `couldn't find remote ref` before .NET is installed. This is consistent with the SHA-256 initialization issue reported upstream in [actions/checkout#1843](https://github.com/actions/checkout/issues/1843). CI now selects the Git object format from the workflow commit hash length, passes it only to checkout, disables credential persistence, and checks that HEAD is exactly GITHUB_SHA. The local SHA-1/SHA-256 exact-commit fetch smoke test and subsequent hosted checkout checks passed. No switch to a mutable branch ref or authentication permission change is required.

The subsequent hosted Windows and Ubuntu builds both passed checkout, verified the exact revision, and installed .NET 10. The next failure was the SDK's GitHub SourceLink rejecting a 64-character SourceRoot.RevisionId. As an interim compatibility measure, implicit SourceLink and Git queries are disabled repository-wide (see [dotnet/sourcelink#1097](https://github.com/dotnet/sourcelink/issues/1097)); CI explicitly supplies GITHUB_SHA as SourceRevisionId. PDB source-server mapping is not generated. Re-enable SourceLink when SHA-256 support is verified. Both hosted jobs passed for alpha.1, alpha.2, alpha.3 and the integrated alpha.4 development build. PR #13 upgraded official Actions to Node.js 24 major tags and passed Windows and Linux CI. The alpha.3 main release workflow also passed the release-only steps using the upgraded Actions. Manual validation remains as listed.


## Alpha.6 localization

Follow the manual acceptance checklist in [localization](localization.md). On 2026-12-30, the maintainer confirmed completion of the manual Alpha.6 check, including virtual displays on a 4K monitor, and approved release. Integrated Windows/Linux [CI run 52743438964](https://github.com/pataho/FireTime/actions/runs/52743438964) passed. Specific DPI combinations, Linux desktop, upgrade and physical timing cases not individually recorded remain in the beta/RC acceptance tracker (#20).

## Automated desktop control-tree checks

Run `dotnet run --project tests/FireTime.Desktop.Checks/FireTime.Desktop.Checks.csproj --configuration Release`. Windows and Linux CI run this executable before publishing preview packages. The test-only Avalonia.Headless package uses the same pinned version as the desktop UI; it is not referenced by the application or published packages.

The checks open the actual main window and virtual displays in a headless environment, use isolated temporary preferences/results paths, disable port enumeration and periodic background work, and advance a deterministic simulation clock. They exercise Czech and English, light and dark themes, normal and compact window sizes, all six modes, target errors, preparation, partial captures, per-lane running and finished values, result highlighting labels, history/navigation, diagnostics, and selecting a new language during an active attempt without restarting or storing simulated results.

These are control-tree checks, not pixel/image comparisons, real monitor or DPI validation, native dialog interaction, installation acceptance, or physical timing verification. Those remain manual.

## Beta.1 focused reliability test plan

- With LV 4.70 listening, finish an attempt and immediately click Disconnect; repeat by closing FireTime. Reopen and verify the exact completed result once. Repeat a disconnect or close while only a partial capture exists: no new result unless an explicit AA reset first commits fully captured independent lanes. Reconnect and verify fresh configuration and earlier saved results. See #50 and #4.
- In a disposable local profile, back up settings/results, exercise corrupt/inaccessible files and an export targeting protected paths. Expect a warning, no overwrite and no result loss. Test valid CSV/TXT export, restart, and upgrade from Alpha.6. See #49.
- Simulate each mode repeatedly with diagnostic view and multiple virtual displays open; run real competitive attempts and compare every result to the device. CI runs a deterministic 360-capture/360-simulation domain regression with 12 durable reloads; it is not a real-time soak, memory profile or physical timer test. See #48/#20.

Beta package CI additionally upgrades the checksum-pinned published Alpha.6 Windows installer and Linux DEB, confirming unchanged local settings/result bytes and retained results after removal. Desktop launch and actual hardware upgrades remain manual.

## Beta.1 follow-up to 2026-12-30 physical alpha.6 testing

The owner verified one attack, two attacks, and one to four relay lanes on LV
4.70, including varying finish order; L2/D3 and P2/D4 were confirmed in relay
mapping. Only active relay channels report target errors. Complete attempts
and settings survived application restart. A serial connection opened while
the timer is already on required a new configuration burst; entering and
leaving the timer menu provided one, whereas AA alone did not. No transmit
command is needed. The external LED display was not validated.

Retest after beta.1 fixes (#54–60):
- Two attacks: confirm both C values are green in result cards and selectable.
- Label edit: success notice expires after five seconds, errors remain readable.
- Two attacks and two/three/four relay lanes: reset after at least one completed
  lane; verify one partial record, correct official values, unfinished lane
  markers, no A5 recall, no duplicate on repeated AA, persistence and CSV.
- Delete a grouped attempt in active and archived results: cancel, confirm,
  restart, export and simulate failed storage. Other records and attempt
  numbering must remain intact.
- Check settings selectors and window titles for all six modes, Czech/English,
  including existing windows across mode changes. Check narrow layouts.
- Open serial listening after timer power-on; expect waiting until new
  configuration, and follow the menu exit guidance.
- Toggle switching targets with target time enabled and disabled. Verify exact
  transitional pairs and unchanged menu exit; keep unknown F2 diagnostic.

This is a retest checklist, not evidence that the beta.1 fixes have passed on
hardware.

## Beta.1 release preparation

PRs #51, #52 and #61 are integrated. The combined PR #61 CI run [52860792801](https://github.com/pataho/FireTime/actions/runs/52860792801) passed protocol, core, headless desktop, dependency audit and package lifecycle checks on Windows and Linux. This does not replace the exact-build manual retest.

For #53, use a disposable profile and back up any real archive. At 100, 500 and 1000 active/archived records, record UI latency (Results open, scroll, label editing, return to dashboard), process working set and GC observations, and elapsed time from captured completion to a durable archive update. Repeat with diagnostics and at least two displays; check close/reopen and exact record count. Record OS, app commit, scenario and measurements in #53. Do not equate synthetic endurance or headless tests with real desktop measurements.

Automated performance baseline (headless, not native desktop acceptance): run `dotnet run --project tests/FireTime.Desktop.Checks/FireTime.Desktop.Checks.csproj --configuration Release -- --performance`. CI executes this separately on Windows and Ubuntu runners. Each isolated profile seeds 100, 500 or 1000 active records plus the same number of archived records, enables diagnostics (500-event cap), opens two scoreboards, measures five durable snapshot writes and five final-frame-to-durable-save-and-UI-pump samples per page, measures page switches, archive selection and scrolling, reports process working set, managed memory, allocation and GC counts, and verifies exact persisted results after reconnect and reopen. Timings are observational (median/max in milliseconds), not universal latency thresholds. These measurements do not establish native rendering, actual disk hardware, competition-length real-time operation or physical timer compatibility.

Large-history rendering is bounded to 25 newest-first attempt cards per page. Check that the first, middle and last pages (including a partial last page) show exact attempt numbers, times and edit/delete actions, that the range and page navigation update, that both toolbars show compact numbered buttons (with a highlighted current page, disabled boundary arrows, and ellipses plus direct jump above seven pages), that switching sessions or returning from another screen starts at page one, and that deleting a final page's last attempt clamps to the last available page. Check copying an older card while incoming results wait for refresh. Export the entire selected session from a non-first page, and verify all rows, not just the visible cards. The performance run still seeds the entire history and times the same navigation and persistence workload; scrolling now measures one bounded page rather than the whole history. Storage and flush semantics are unchanged. Baseline measurements and follow-up evidence are recorded in #53.

Before approval, record the critical LV 4.70 retest (#20/#4/#5/#50/#56), confirm data protection and retention (#49/#57), and document blocked peripheral checks (#2/#3/#11/#16/#28/#53). Use the exact candidate CI artifacts; maintain backup copies before schema-4 migration. The release-assets job prepares all four downloads and SHA256SUMS.txt without publishing. Publication requires an approved main merge titled exactly `release: v0.2.0-beta.1`.

## Beta.1 owner retest — 2026-12-31

Owner-reported Windows/LV 4.70 acceptance: 31 planned checklist items were reported as passing in conversation, but this is not 31 independently verified artifacts. Exact tested build identifier was not recorded; verify against the final candidate.

- #50: completed result retained after immediate USB unplug and after close/reopen; incomplete-run recovery succeeded after restarting the timer. The physical timer froze during USB disconnect/reconnect with one target captured, also reproduced with FireTime closed (#4). Exact cause unknown. Restart the timer, reconnect manually and require fresh configuration.
- #56: both two-attack lane orders, no completed lanes, four relay lanes finishing 3 then 1, repeated reset and restart passed. Physical last-time memory was unchanged; no actual partial A5 message was emitted. The CSV was inspected in the test session: attempts 38/39 retained only the completed attack lane (10.113 s and 14.733 s); attempt 41 retained lanes 3 and 1 (6.836 s and 9.191 s) with correct finish order. Missing lanes were omitted.
- #49: native CSV dialog rejected results.json and settings.json; restart integrity and normal export confirmed. Real permission/corrupt-file and upgrade checks remain pending; extension rejection alone does not isolate the protected-path guard.
- #54/#55/#58: owner confirmed green final times, edit notification expiry, mode-specific display labels, both languages and themes. Alpha.6 4K acceptance remains recorded separately.
- #57: owner confirmed deletion checklist (cancel, confirm, grouped attempt, restart, recall, CSV). Failed storage remains automated coverage.
- #59/#60: owner confirmed synchronization checklist and all four switching-target/target-time combinations. No new raw configuration traces supplied; F2 remains unknown.

Open corrective work before Beta.1: export success notice expiry (#55) and retain the last completed dashboard result with explicit disconnected indication (#64). Retest both after implementation. Actual desktop performance (#53), physical installation/upgrade (#3), mixed DPI (#2), external LED (#11), and remaining hardware edge cases are not established by this session. Final CI and explicit owner approval remain required; release PR #63 must not be merged yet.


## Beta.1 follow-up fixes (#55 and #64)

The export success message now uses a five-second revision-guarded expiry on
Results and Diagnostics, clears on page changes, and retains actionable errors.
Empty export and history-action status rows collapse completely, leaving normal
section spacing. Their controls update in place rather than rebuilding the page.

On disconnect, a completed capture from the current connection remains visible
on Dashboard and compatible scoreboards with an explicit disconnected label.
This is a display-only snapshot; live configuration, estimates and recall
remain invalidated. An interrupted attempt is not shown as a completed result.
A new connection clears the snapshot; history/CSV are unaffected.

Manual retest on the exact candidate (pending):
- Export CSV and TXT, repeat quickly, navigate away/back, cancel, and try a
  protected or unwritable destination. Success expires; errors stay readable.
- Complete and unplug in all six modes with existing scoreboards open; check
  exact values, lane mapping, visible disconnected marker, reconnect controls
  and no additional history rows. Repeat after an incomplete attempt and after
  reconnect; no stale results should be shown as live.
- Check Czech/English and both themes; verify normal spacing in Results and
  Diagnostics before and after a notice, and that selection survives expiry
  even when the status row collapses. Headless checks cover the status lifecycle,
  empty status row visibility and synthetic
  serial streams; actual device and native dialogs still require retest.

## Beta.1 pagination owner acceptance — 2026-12-31

Owner verified the corrected numbered pagination and compact scrollable page selector with a 1,000-result history on 2026-12-31 (PR #68). This is focused visual acceptance, not a measured native desktop endurance or latency test. The selector has a 200 logical pixel maximum dropdown height and wider selected-number field; individual pagination controls wrap. Verify both toolbars at narrow widths and in both themes during remaining desktop acceptance. Full-session exports and durable storage are unchanged.

## Beta.1 final focused acceptance — 2026-12-31

Maintainer acceptance (2026-12-31): #49/#50/#55/#56/#57/#64 explicitly reported tested successfully; #53 reported tested with behavior consistent with CI. Earlier focused owner acceptance covers #54/#58/#59/#60 and the 1,000-result pagination fix. #48 is covered by automated endurance and dependency checks. No independent native latency samples or exhaustive OS/DPI matrix were supplied. Remaining peripheral and broader acceptance (#2/#3/#4/#11/#16/#20/#28) stays open; #39 tracks release through stable.

Release PR #63 is prepared to close #48, #49, #50, #53–#60 and #64 on merge into main, subject to final CI and explicit maintainer release approval.

## Accepted Beta.1 limitations — 2026-12-31

Maintainer explicitly accepted the remaining Beta.1 limitations on 2026-12-31. Defer mixed-DPI/multi-monitor (#2), native Linux installation (#3), external LED (#11), remaining protocol edge cases (#16) and peripheral acceptance (#28) to RC; continue broader field acceptance (#20) during beta. Document the physical timer freeze on USB disconnect (#4), reproduced with FireTime closed; restart the timer and reconnect manually with fresh configuration. These issues remain open and are not represented as passed. This acceptance does not authorize release merge.

## Beta.2 focused acceptance — pending

- #69: check navigation and About display the same actual version (0.2.0-beta.2 on this build, without commit metadata in the header). Check both languages and compact layout.
- #70: inspect every dropdown in both themes, including archive names, COM ports, timer profile, simulation modes, display monitor/labels, new session type, language, update channel and compact page selector. Verify keyboard focus, selection, escape, scrolling, popup size and alignment with long names, narrow windows and high DPI on Windows and Linux.
- Normal selectors size to their content and align left instead of filling the page. The Results session selector instead uses a stable 480 × 38 logical-pixel closed size (fits the supported minimum window width); long selected names are ellipsized, with full text on hover and wrapped in the popup. Verify no selector resize when switching between short and long session names, including the minimum window width and high DPI. The compact page selector keeps its previous width.
- Automated headless checks cover the header version, selector palette, alignment, bounds and basic selection; these do not establish native popup visual acceptance.
- CI checks upgrades from checksum-pinned published Beta.1 packages. No history schema or timing changes are intended. Prior Beta.1 acceptance and open limitations remain unchanged.


## RC.1 audit regression additions

- Headless CZ/EN estimate ceiling, retaining 999.999 s exact capture; conflicting relay results lose final highlighting on fixed-lane and all-lanes scoreboards, valid completion and recall restore it.
- Fake delayed serial stop: status is visible, reopening is refused while the old worker owns the port, and all accepted captures are persisted before disconnect.
- CSV partial status and omission of missing lanes; injected export-write failure preserves prior bytes; normal replacement succeeds.
- Headless archive performance checks explicitly join the background checkpoint when measuring save-to-disk completion and verify persisted results. These are not new physical tests. Long-duration competition test, physical Linux upgrade and Windows signing remain deferred by the maintainer.


## RC.1 recovery and supply-chain checks

- Automated recovery tests cover first save, rolling prior archive, immutable same-day checkpoint, seven-day rotation, unrelated-file retention, corrupt-source rejection, injected backup failure and retry, temporary cleanup, and exports resolving to backup aliases.
- NuGet lock files cover all projects for net10.0, linux-x64 and win-x64; the Windows single-file installer has a separate locked dependency graph for SDK-managed ILLink tooling, and the SDK is pinned in global.json. CI restores in locked mode and uses reviewed full Action commit SHAs. Verify on both platforms and the published package graph before RC.1. No physical endurance retest is implied.

## RC.1 acceptance summary — 2027-01-01

- Maintainer reported prior focused physical regression acceptance (12 scenarios), Windows installation/upgrade/uninstall, Linux installation/uninstall and non-root serial access. No repeat full physical regression requested. Exact prior build/OS matrix was not recorded.
- [PR #76](https://github.com/pataho/FireTime/pull/76) passed integrated Windows/Linux checks; [PR #78 CI](https://github.com/pataho/FireTime/actions/runs/53166394560) passed both OS checks and release-asset generation, including backup failure and retention regressions and locked single-file publication. Manual local recovery on real competition data is not claimed.
- Long-duration physical test deferred until first competition; native Linux upgrade and Windows signing deferred beyond stable. Mixed DPI/monitor disconnect, peripheral LED/protocol research and additional hardware remain unverified. Only a separate stable approval may establish stable release.
- Final release candidate CI must verify exact RC.1 version, package upgrade from published Beta.2, four downloads and checksums before publishing.

## Stable acceptance — 2027-01-01

Maintainer reported RC.1 working correctly and requested stable preparation. No functional changes are intended. Prior physical and native desktop acceptance stands; final automated CI checks upgrade from published RC.1. Long-duration competition testing, native Linux upgrade, signing and unverified peripheral/display scenarios remain deferred. No new physical test is claimed.
