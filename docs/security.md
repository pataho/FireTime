# Security maintenance

Tracked in #82. The published 0.2.0 assets are unchanged.

GitHub CodeQL Default Setup is already enabled, as confirmed by the initial PR analysis upload rejection. Retain native CodeQL rather than duplicating it in advanced setup. The security workflow adds dependency review for pull requests and offline zizmor workflow analysis. All jobs use GitHub-hosted runners and scoped permissions. Review the initial results before requiring these checks in branch protection. Verify native CodeQL language coverage and scan results in the Security tab; do not enable advanced setup concurrently.

Existing NuGet audit covers transitive dependencies and warnings are treated as errors in project settings; confirm restore logs and runtime-specific coverage. Dependabot checks NuGet and Actions weekly. Review updates manually and refresh all affected locks.

Maintainer settings to verify: dependency graph, Dependabot alerts and security updates, secret scanning and push protection, private vulnerability reporting, branch protection, runner isolation. Do not execute untrusted fork code on self-hosted runners.

Scorecard runs only on main pushes and weekly on the default branch; the action rejects non-default branches. It uploads SARIF and publishes public scores only on main. Review findings rather than enforcing an arbitrary score. Classic branch protection may not be visible to the default token; do not grant an administrative PAT merely to improve the score.

Remaining work: secret-scanning gap assessment, inventory coverage validation, and live release provenance verification. See SECURITY.md for reporting.

## Daily dependency audit

The NuGet vulnerability audit runs daily at 05:15 UTC on the default branch, on trusted branch pushes and on manual request. It restores all source and test projects with locked dependencies and explicitly enables all-severity transitive NuGet audit with warnings treated as errors. It also restores the Windows single-file publish graph with the existing release flags. It does not update dependencies or publish releases. Investigate audit failures, including unavailable advisory feeds; do not suppress them to obtain a green check. This does not replace scanning the actual distributed native/runtime payloads.

## Payload inventory and vulnerability scanning

CI generates CycloneDX SBOMs from the flat Windows and Linux publish payloads and scans them with Grype. Reports are retained as FireTime-security platform artifacts. Findings are currently report-only; review high and critical matches before approving releases. A successful scan is not proof of complete coverage.

Baseline: [CI run 53181199619](https://github.com/pataho/FireTime/actions/runs/53181199619), 2027-01-01, Grype 0.122.1, database built 2027-01-01 06:21 UTC. Windows: 39 packages, zero matches; Linux: 22 packages, zero matches. These counts do not establish coverage of the embedded Windows single-file runtime, native libraries or final installers. Validate against publish manifests and bundle inventory before claiming full coverage.

## Release provenance

The release workflow verifies SHA256 checksums, attests final release assets and verifies provenance before publication. The privileged job is restricted to approved main release pushes. For a future attested release, use `gh attestation verify <asset> --repo pataho/FireTime --signer-workflow pataho/FireTime/.github/workflows/ci.yml`. Existing 0.2.0 assets are not retroactively attested. Live OIDC issuance and verification remain untested; provenance is not Windows Authenticode signing. Advance the release-specific version and authorization guard for the next approved release.
