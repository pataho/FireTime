# Architecture and decisions

## Product scope
FireTime complements a physical timer rather than replacing its measurement. Start/reset/finish events originate from hardware. The first release is a timing companion, not a complete competition administration system. The first target device is LV (casomiry.com), version 4.70 as reported by the owner. Earlier LCD466/4 naming was based on the original product reference; do not infer cross-version compatibility. Keep the driver version-aware.

## Component boundaries
- **FireTime.Protocol** (created): pure, framework-independent wire-format decoders, typed values, evidence-backed test vectors.
- **FireTime.Devices** (RX implemented): serial discovery and background read worker; bounded streaming decoder in Protocol.
- **FireTime.Core** (demo and live sessions implemented): session and attempt state, configuration snapshots, observable events, authoritative integer milliseconds, connection/stale status.
- **FireTime.Desktop** (implemented in code-only controls, MVVM separation planned as complexity grows): Avalonia desktop shell, Czech/English labels, responsive light/dark theme, dashboard, results, configuration and opt-in debug.
- **Virtual displays**: independent windows subscribing to the selected shared session (implemented); shared timing snapshots, explicit monitor selection, saved geometry, per-kind layout/visibility and timer-controlled or classic labels are implemented. Mixed-DPI acceptance remains pending.
- **Persistence / integrations**: atomic JSON preferences and result archives plus CSV export are implemented in Core; a versioned event schema/local API remains planned. SQLite is not currently used. No network listener by default; decide authorization before exposing one.

Dependency direction: Desktop -> Core and Devices; Core -> Protocol; Devices -> Protocol. Pure decoding has no dependency on GUI, serial APIs or database. Keep I/O cancellation explicit. Preserve original bytes and receive timestamps in opt-in diagnostics; use integer milliseconds for results.

## Version-aware receive path

The explicit device profile owns the serial parameters, quiet-gap interval, decoder factory and local timing-estimate policy. The generic serial listener constructs a fresh decoder per connection; it never sends data. `ITimingProtocolDecoder` emits typed `TimingMessage` events with raw diagnostic bytes. The live `TimingSession` handles domain events without interpreting wire opcodes; only the legacy LV 4.70 regression fixture in DemoSession retains its delimited byte entry point; the desktop demonstration emits typed events directly. The settings selector resolves the saved profile ID (migrating the known legacy display name); unknown profile IDs cannot connect. The single registered profile is LV 4.70. Synthetic tests exercise a different test-only encoding; this is not support for a real additional device.

Keep device configuration and result mappings inside the profile decoder. The typed result model carries verified attack and independent-lane events. See [capture plan](protocol/lv-4.70-capture-plan.md). Do not register an LV 4.57 profile until its protocol and serial behavior have been verified.

## Device-independent measurement contract

The neutral `TimingDomain.cs` owns the persisted sport mode identifiers, measurement topology (independent lanes versus attack pairs), and `TimingDeviceCapabilities`. A profile explicitly declares supported modes, preparation, recall, target status, optional device settings, display labels and the accepted result limit. The live session rejects configurations not supported by the selected profile, filters unsupported fields, and validates lane IDs, side values and captured time bounds before recording results. The desktop and history store use the neutral mode catalog rather than a device decoder. An adapter may emit either a first-side/final pair or explicit absolute side captures; the session supports either format, but does not mix them within an attempt.

The common model deliberately covers the six existing fire-sport topologies (one selecting attack, two concurrent attacks, and one to four independent lanes). Persisted mode values and schema-1–3 archives remain readable (schema 4 on save); their numbers are not a wire contract. The LV decoder explicitly maps wire values to these identifiers. A device with a new transport, more lanes, a different result topology or a larger time domain requires extending the common contract and UI with verified evidence rather than pretending it is already supported. Only serial receive transport is in scope. TCP and UDP are not planned; additional measurement modes are introduced only from evidence for newly supported physical timers. No real additional device is registered.

## Adding a serial timing-device profile

1. Capture the identified device/version and known serial settings, including startup, configuration, target states, start/reset, results and any recall behavior. Keep observed, inferred and unknown behavior separate; record sanitized examples under `docs/protocol/`.
2. Implement a profile-specific decoder conforming to `ITimingProtocolDecoder`, returning typed `TimingMessage` events with raw diagnostic bytes. Own wire framing, time encoding and configuration mappings in that decoder; never assume LV 4.70 opcodes.
3. Declare explicit `TimingDeviceCapabilities`, supported modes and serial parameters, a stable profile ID and model name, a fresh decoder factory and local elapsed-time policy. Unknown or unsupported data must not produce official results.
4. Add exact-frame, split-read, malformed/interrupted measurement and domain regression cases, including profile preference/reset and persistence checks. Register the real profile only once its behavior is verified; test-only profiles must never appear in the live selector.
5. Verify the dashboard, displays, history, CSV and actual hardware; update the supported-device documentation. Extend the common topology only when evidence requires it, not to anticipate hypothetical devices.

## Multi-mode timing (alpha.5)
All six LV 4.70 measurement formats are supported from observed hardware captures. Independent lanes retain their own finish times; simultaneous attacks track each pair independently. Completed results are stored once per start, with mode-aware history and CSV export. An explicit reset during a multi-lane attempt preserves only finished independent lanes as a partial record, never in the hardware recall cache. Schema-4 archives migrate earlier schemas, add explicit partial status and preserve deleted attempt numbers; optional local attempt labels are captured at start and can be edited or cleared on completed active/archived results when history management is allowed. Live edits are saved atomically before updating the view; simulation edits remain in memory. Captured times, timestamps and device metadata are unchanged. New completed attempts snapshot the selected device profile ID and display name; old records without these optional schema-3 fields stay unknown. The simulation owns its own history and emits scheduled typed events for all six modes, with no serial access. Physical UI acceptance and remaining protocol edge cases are pending.

## UI decisions
Czech/English localization with Czech default; avoid raw HEX details in normal views except the concise unknown target-time configuration value in read-only Settings; keep full traffic in opt-in Diagnostics. User selects serial device in Settings (Windows COM ports, Linux /dev/tty*). Read hardware configuration separately from preferences; do not offer unsupported writes. Handle unknown configuration, disconnected/stale values, incomplete attempts, and unverified modes explicitly. Design for keyboard access, large digits, 4K, mixed-DPI displays and scalable windows. Simulator visibly marked; never mix demo and live results.

## Distribution
Target .NET 10 and Avalonia; the exact desktop and serial-port dependency versions are pinned in the project files and documented in THIRD_PARTY_NOTICES.md. Windows x64 and Linux x64 portable archives, Inno Setup per-user Windows installer using official .NET single-file deployment from alpha.4 and universal Debian 12/13 and Ubuntu 22.04/24.04/26.04 amd64 .deb are published as pre-release assets with SHA256 checksums. CI runs regression and package lifecycle checks; exhaustive physical desktop, mixed-DPI and hardware reconnect acceptance remain pending before a stable release. The owner confirmed alpha.4 Windows installation and physical timer communication. Version via SemVer, pre-releases until verified. Settings > About offers a manual, unauthenticated HTTPS request to the public FireTime GitHub Releases API (issue #10). It compares SemVer tags, filters by the saved Release (stable only) or Pre-release (stable and prerelease) channel, defaults to Pre-release for prerelease builds and Release for stable builds when no preference is saved, ignores drafts and offers only a link to the release on GitHub. No background requests, telemetry, token, automatic download or installation; a timeout or unavailable service does not affect timing. FireTime is licensed under GPL-3.0-only with the documented section 7 additional terms.

## Decisions pending
Czech/English localization shipped in alpha.6; release signing is a decision for RC.1. Integration interface/authentication and additional real timing devices are outside the 0.2.0 release scope. See the [roadmap](roadmap.md).


## Localization

UI text is resolved by the immutable `UiText` catalog and desktop `L` facade at launch. Diagnostics retain language-neutral templates and raw bytes independently of the presentation. Language preference is local and never changes the timing domain, device identifiers or result CSV format. See [localization](localization.md).

## Beta.1 reliability boundaries

The serial-to-UI callback queue preserves FIFO order. Cancellation joins the current worker and drains accepted callbacks on the session-owning UI thread before connection invalidation or window close. No new reads after cancellation; the already in-flight read is processed. Disconnect/fault alone never commits unfinished attempts; explicit AA reset may save a partial record containing only fully captured independent lanes. The data stores distinguish missing files from read failures; unreadable existing archives are write-blocked. Export requires a local expected-extension destination outside the protected settings/results paths (ordinary symbolic links are resolved; hardlinks, concurrent external modification and crash durability across filesystems are not guaranteed).


## RC.1 audit hardening

The timing UI caps its two-decimal running estimate at 999.99 seconds, without changing authoritative millisecond values. Dashboard and relay scoreboards share phase-aware result highlighting; a conflicted measurement cannot retain final-result emphasis.

Automatic capture persistence has one off-thread writer, with at most one snapshot in flight and later captures coalesced in the UI-owned history. Disconnect/close and explicit history mutations join the writer before continuing. The JSON schema and atomic replacement mechanism are unchanged. Forced termination before commit remains a data-loss window; the saving status is explicit. Serial callbacks remain ordered and are never silently dropped; the queue is not a hard real-time or bounded-memory guarantee. If a driver delays shutdown, the UI warns after three seconds while retaining exclusive port ownership and still drains accepted callbacks on completion. No forced worker abandonment is introduced.

The LV 4.70 wire format has no established checksum or sequence number. Existing fail-closed behavior is retained: a data-error attempt is not committed, including previously finished lanes, unless it had already been fully recorded; the ordinary explicit-reset partial policy is unchanged. No unverified protocol behavior is added. CSV appends a partial/complete status column and local exports use same-directory temporary replacement.


### Local recovery copies

Each archive commit validates the previous on-disk snapshot and writes flushed same-directory temporary recovery copies before primary replacement. One rolling predecessor and seven first-of-day UTC snapshots preserve the full versioned archive without changing its schema. Retention pruning is best-effort, after successful commit, and does not remove unrelated filenames. A corrupt current archive is not used as a backup source; a failed backup prevents primary replacement. Ordinary shutdown joins the existing single background writer. Recovery is explicit and offline; no automatic rollback silently substitutes historical results. Local backups do not protect against disk loss.
