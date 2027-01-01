# Roadmap

Track release gates in [#39](https://github.com/pataho/FireTime/issues/39), physical acceptance in [#20](https://github.com/pataho/FireTime/issues/20), and progress in [GitHub Issues](https://github.com/pataho/FireTime/issues). Versions below are target checkpoints, not calendar commitments. Passing CI proves automated checks, not physical hardware acceptance.

## Released foundations

- 0.1 desktop preview: Czech Avalonia shell, simulation and independent full-screen displays.
- 0.2.0-alpha.1–alpha.4: receive-only LV 4.70 one-attack measurement, durable competition/training history, CSV, target diagnostics, display options, update channels, Windows single-file installer and Debian/Ubuntu package.

## Development to 0.2.0

| Version | Scope | Exit criteria |
| --- | --- | --- |
| 0.2.0-alpha.5 | Feature-complete six-mode LV 4.70 alpha | Focused hardware/UI and history/upgrade checks, CI, known limitations documented |
| 0.2.0-alpha.6 | Czech/English localization | Both languages complete; settings, timing, data, displays and CSV regression checks |
| 0.2.0-beta.1 | Feature freeze and field validation | Critical hardware, result integrity, recovery and desktop acceptance; fix defects |
| 0.2.0-rc.1 | Release candidate | No release blockers, final distribution and documentation acceptance, CI |
| 0.2.0 | Stable release | Approved RC evidence, supported scope and limitations documented, verified release assets |

### Alpha.5 — published multi-mode hardware pre-release (acceptance ongoing)

- All six LV 4.70 modes: one attack, two simultaneous attacks, and one to four independent relay lanes. Hardware result formats captured; mode-aware session, overview, displays, results, history and CSV implemented ([#5](https://github.com/pataho/FireTime/issues/5)).
- Device-neutral timing domain, profile capabilities and version-specific decoder/serial settings, with a test-only synthetic profile. LV 4.70 is the only supported real profile ([#28](https://github.com/pataho/FireTime/issues/28)).
- Six-mode simulation, optional labels captured at start, editable completed labels including archives, compact pencil action, recorded device profile/model, time followed by date, settings scroll preservation and schema-3 migrations.
- Integrated Windows/Linux [CI run 52719376604](https://github.com/pataho/FireTime/actions/runs/52719376604) passed; physical acceptance remains ongoing.
- Physical acceptance remains open: smoke-test six modes in simulation and with LV 4.70 (including reset/recall, exact lane/target values and displays), verify result edit/copy/export, settings and history after restart, and upgrade from alpha.4 without losing saved data. Unrecorded physical checks remain unverified and carry into beta.1. Do not approve known data-integrity or result-mapping defects.

### Alpha.6 — localization (last planned feature alpha)

- Implementation and acceptance: [#31](https://github.com/pataho/FireTime/issues/31): centralized Czech and English resources, persistent language choice (Czech default), fallback for missing strings.
- Translate navigation, settings, dashboard, results, diagnostics, dialogs, status/errors and virtual displays. Keep user-entered labels, raw HEX, authoritative integer milliseconds, persisted data and established CSV format unchanged.
- Verify language changes, preference migration, serial continuity, both themes, responsive/high-DPI layouts and open displays; document restart requirements and adding languages.
- Headless desktop control-tree regression checks for both languages/themes and six simulated timing modes passed on Windows and Linux ([CI run 52743438964](https://github.com/pataho/FireTime/actions/runs/52743438964)). The maintainer completed a manual Alpha.6 check including virtual displays on a 4K monitor on 2026-12-30; detailed mixed-DPI, Linux desktop, upgrade and physical timing scenarios carry into beta.1.
- Maintainer approved the Alpha.6 pre-release on 2026-12-30. Publish only after final release CI passes. No unrelated feature expansion; beta.1 begins the feature freeze.

### Beta.1 — feature freeze and acceptance (published)

- Complete remaining scenarios in [#20](https://github.com/pataho/FireTime/issues/20): exact millisecond comparison, lane and target assignment, both first-target orders, simultaneous/interleaved attacks, combined masks, reset/recall and interrupted attempts ([#5](https://github.com/pataho/FireTime/issues/5)). Run consecutive attempts with diagnostics and displays active; no lost or duplicate completed results.
- Verify serial connection/recovery, busy/unavailable port, unplug during measurement and preservation of history ([#4](https://github.com/pataho/FireTime/issues/4)); finish profile acceptance ([#28](https://github.com/pataho/FireTime/issues/28)).
- Exercise history migration, restart, atomic persistence failures, edits, archive safeguards and CSV; simulation must remain isolated.
- Verify display placement, independent preferences, mixed DPI/4K, fullscreen and monitor disconnect ([#2](https://github.com/pataho/FireTime/issues/2)), plus real Windows and supported Debian/Ubuntu installation/launch/removal ([#3](https://github.com/pataho/FireTime/issues/3)).
- Check physical external LED settings and investigate FF/F2/F4 where hardware is available ([#11](https://github.com/pataho/FireTime/issues/11), [#16](https://github.com/pataho/FireTime/issues/16)); never invent unsupported semantics. Document unresolved peripheral limitations and their impact.
- Fix defects, add regression fixtures and repeat beta releases only if needed. No new features after the freeze. Code audit fixes for serial teardown (#50, PR #51), storage/export protection (#49, PR #52) and endurance/dependency checks (#48, PR #52), plus physical alpha.6 findings (#54–60, PR #61), are integrated into development/beta1. CI for #61 passed on both platforms ([run 52860792801](https://github.com/pataho/FireTime/actions/runs/52860792801)). Remaining physical retests and actual desktop performance measurements (#53) are not inferred from CI.

Owner retest (2026-12-31): focused reliability and GUI scenarios reported passing; see [desktop validation](desktop-validation.md#beta1-owner-retest--2026-12-31) for evidence and gaps. PR #66 implements export notification expiry (#55) and disconnected dashboard result retention (#64); focused post-fix physical acceptance remains pending. PRs #67/#68 bound history rendering and refine pagination. Owner verified the corrected numbered pagination and compact scrollable page selector with a 1,000-result history on 2026-12-31 (PR #68). This is focused visual acceptance, not a measured native desktop endurance or latency test. Document the reproduced timer freeze (#4), resolve or explicitly disposition remaining acceptance/performance checks, and run final candidate CI. Release PR #63 remains unapproved.

### Beta.2 — desktop usability fix (published)

- Resolve [#69](https://github.com/pataho/FireTime/issues/69) using assembly version metadata and [#70](https://github.com/pataho/FireTime/issues/70) by styling dropdown controls consistently.
- Validate both themes and languages, native popup behavior, long session names and compact pagination. Automated checks and native desktop visual checks are separate.
- Keep measurement logic, persistence schema and accepted Beta.1 limitations unchanged. Check upgrade from Beta.1 packages, final candidate CI and explicit maintainer approval before publishing.

### RC.1 — release candidate

- Maintainer acceptance (2027-01-01): Windows install/upgrade/uninstall, Linux install/uninstall/ordinary-user serial access and twelve focused physical regressions completed on prior builds; no repeat of the full physical suite requested. Physical long-duration testing is deferred until the first competition, native Linux upgrading and Windows signing are deferred beyond stable. RC-specific backup/restore and audit regressions passed automated CI in [#76](https://github.com/pataho/FireTime/pull/76) and [#78](https://github.com/pataho/FireTime/pull/78); manual restore on a real profile is not claimed. Keep peripheral research, mixed DPI and future profile acceptance open where unverified.
- Final RC release gate: exact candidate Windows/Linux CI, four distributions plus SHA256SUMS.txt, explicit approved main merge. Stable remains a separate decision.

- Regression fixes only. Re-run the full automated suite and critical physical scenarios on exact candidate builds.
- Verify version metadata, update channels, supported platforms/device matrix, clean install, upgrade, uninstall and retained archives/exports. Check portable ZIPs, Windows installer, universal Debian/Ubuntu package, checksums and dependency/license notices.
- Decide whether to sign Windows packages; if unsigned, explicitly document SmartScreen behavior. Signing is not yet implemented and not a mandatory release feature.
- Review release notes, README, installation/upgrade documentation, known limitations and support/reporting instructions. Repeat RC only if a release blocker is discovered.

### 0.2.0 — stable

Maintainer accepted RC.1 on 2027-01-01 and requested stable preparation without functional changes. Publication requires final CI and explicit merge approval. Deferred field, display and peripheral work remains tracked in #2, #11, #16, #20 and #77.

- Required gate: no known defects that create incorrect official results, lose/duplicate history, corrupt archives or allow unsafe synchronization. Complete measurement-critical physical acceptance; verify supported Windows/Linux desktop environments and distribution.
- Peripheral limitations may remain only if documented and explicitly accepted by the maintainer; unverified behavior must not be advertised as supported. The physical timer remains authoritative; no timing certification is claimed.
- Publish only after explicit maintainer approval, passing CI and review of the final development-to-main release PR. Verify stable tag, version/channel selection, release notes, checksums and downloadable assets.

## Release mechanics

Create `development/<release>` from the last approved release. Feature/fix/docs PRs target that branch. Keep `main` at the last approved release; only the final release PR may merge into it, following [development guidelines](../AGENTS.md). Prefer additional beta/RC versions to waiving release gates.

## Out of scope for 0.2.0

- Additional real timing devices are evidence-driven, not a prerequisite. Add modes only when a newly supported real device requires them; do not speculate. LV 4.57 is not currently supported.
- TCP/UDP, saved serial communication playback, filtering by team label, device writes, new competition-management functionality and integration APIs are not planned for this release. Future integrations require a separate scope/security decision.
- No automatic reconnect/heartbeat assumptions, official timing certification or guaranteed parity with undocumented external LED behaviors.

See [Releases](https://github.com/pataho/FireTime/releases) for published versions and [desktop validation](desktop-validation.md) for executable manual checks.

## Beta.1 final focused acceptance — 2026-12-31

Maintainer acceptance (2026-12-31): #49/#50/#55/#56/#57/#64 explicitly reported tested successfully; #53 reported tested with behavior consistent with CI. Earlier focused owner acceptance covers #54/#58/#59/#60 and the 1,000-result pagination fix. #48 is covered by automated endurance and dependency checks. No independent native latency samples or exhaustive OS/DPI matrix were supplied. Remaining peripheral and broader acceptance (#2/#3/#4/#11/#16/#20/#28) stays open; #39 tracks release through stable.

Release PR #63 is prepared to close #48, #49, #50, #53–#60 and #64 on merge into main, subject to final CI and explicit maintainer release approval.

## Accepted Beta.1 limitations — 2026-12-31

Maintainer explicitly accepted the remaining Beta.1 limitations on 2026-12-31. Defer mixed-DPI/multi-monitor (#2), native Linux installation (#3), external LED (#11), remaining protocol edge cases (#16) and peripheral acceptance (#28) to RC; continue broader field acceptance (#20) during beta. Document the physical timer freeze on USB disconnect (#4), reproduced with FireTime closed; restart the timer and reconnect manually with fresh configuration. These issues remain open and are not represented as passed. This acceptance does not authorize release merge.


Post-stable desktop orchestration refactor: [#77](https://github.com/pataho/FireTime/issues/77). Not an RC.1 blocker.
