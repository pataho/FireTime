# FireTime development instructions

- Prefer incremental, reviewable changes. Use feature branches and PRs for substantial work; keep main stable. Do not force-push or rewrite history.

## Branching and release workflow

- Use `development/<release>` as the integration branch for each release (currently `development/stable`). All feature, fix, documentation, test and release-preparation PRs for that release must target its development branch, never `main` directly.
- Keep `main`, `development/*` and `release/*` protected against deletion; delete completed unprotected source branches automatically after merging their PRs.
- Base new release-scoped feature branches on the corresponding development branch. Integrate and validate all approved release changes, including version metadata and publication workflow, in that development branch before opening the final release PR.
- Keep `main` at the last approved release. Only the final release PR from the corresponding development branch may merge release changes into `main`, after required CI checks pass and the owner explicitly approves the release. Do not merge individual feature branches or separate release-preparation branches into `main`.
- Verify PR base/head, release version, publication trigger and required checks before merging. Do not bypass branch protection. For rollback, use an approved revert PR without rewriting history.

## Engineering guidelines

- Product: FireTime, a desktop companion to fire sport timing devices, initially LV (casomiry.com), version 4.70 as reported by the owner. Czech and English UI; use English for code, identifiers, technical docs and commit messages.
- Target C#/.NET 10 and Avalonia UI. Keep protocol/device, application state, UI, persistence and integrations separate. No UI dependency in protocol/domain code.
- Record evidence before adding a device behavior. Distinguish observed, inferred and unknown protocol details. Identify the tested device and version; do not assume compatibility with other LV versions. Do not treat different lane modes as interchangeable or map results outside hardware-verified identifiers. See docs/protocol/lv-4.70.md.
- Result highlighting: for a fire attack, compare the two captured times within that attack and highlight the greater time after both finish; equal times highlight both. Independent lanes highlight their own captured finish without comparing against other lanes. All six mode result formats were captured on LV 4.70; untested edge cases remain provisional.
- Hardware timestamps/results are authoritative. PC-derived elapsed/countdown values are not official results. Distinguish running times from captured results using phase labels and colors; per the owner, omit approximation symbols and estimate disclaimers in the timing UI. Never synthesize official results.
- RX only by default; no arbitrary commands, probing or TX until explicitly approved and supported by documented/tested hardware behavior. Consider RTS/DTR behavior and disconnects.
- Serial I/O off UI thread. Handle cancellation, partial reads, framing, stale state, unplugging and reconnect; do not silently invent synchronization.
- Keep HEX and technical logs in opt-in debug view. Show approachable localized labels, status and clear actionable errors. Do not expose competitor data or secrets in diagnostics.
- Verify resize, keyboard accessibility, light/dark theme, 100–200% scaling, 4K and multiple monitors; do not assume one desktop or DPI.
- Add regression cases for every newly verified protocol message, with exact bytes and expected values. Test on Windows and each supported Linux distribution before claiming hardware compatibility.
- Do not commit proprietary EXEs, extracted assemblies, personal email, raw captures with personal data or credentials. Only include sanitized protocol examples.
- Release plan: versioned self-contained Win x64 installer and universal Debian/Ubuntu amd64 .deb; CI build/test before packaging. Use scoped permissions, pin application dependencies, pin official GitHub Actions to reviewed full commit SHAs with readable version comments and avoid undocumented release changes.
- Update docs and test evidence in the same change; explicitly mark unverified work. Do not introduce a public license or publish releases without owner agreement.

- FireTime's original material is licensed under GPL-3.0-only with the section 7 terms in ADDITIONAL_TERMS.md. Preserve SPDX notices and original project attribution; do not modify the license or additional terms without owner agreement.
- Preserve third-party license/notice documents verbatim and separately from FireTime's own license. Commit NuGet lock files for all projects and both supported runtime identifiers, restore in locked mode in CI, and explicitly refresh/review the graph with dependency changes. Keep the SDK pinned in global.json; the Windows single-file publish uses separate lock files for its SDK-managed tooling. Refresh those locks as well when packages or SDK change. Review new NuGet dependency identities and versions in the resolved publish graph; regenerate the notice inventory before packaging or publishing.

