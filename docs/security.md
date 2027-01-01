# Security maintenance

Tracked in #82. The published 0.2.0 assets are unchanged.

GitHub CodeQL Default Setup is already enabled, as confirmed by the initial PR analysis upload rejection. Retain native CodeQL rather than duplicating it in advanced setup. The security workflow adds dependency review for pull requests and offline zizmor workflow analysis. All jobs use GitHub-hosted runners and scoped permissions. Review the initial results before requiring these checks in branch protection. Verify native CodeQL language coverage and scan results in the Security tab; do not enable advanced setup concurrently.

Existing NuGet audit covers transitive dependencies and warnings are treated as errors in project settings; confirm restore logs and runtime-specific coverage. Dependabot checks NuGet and Actions weekly. Review updates manually and refresh all affected locks.

Maintainer settings to verify: dependency graph, Dependabot alerts and security updates, secret scanning and push protection, private vulnerability reporting, branch protection, runner isolation. Do not execute untrusted fork code on self-hosted runners.

Scorecard runs only on main pushes and weekly on the default branch; the action rejects non-default branches. It uploads SARIF and publishes public scores only on main. Review findings rather than enforcing an arbitrary score. Classic branch protection may not be visible to the default token; do not grant an administrative PAT merely to improve the score.

Remaining work: secret-scanning gap assessment, SBOM of actual packaged payloads, Grype and release attestations. No claim of completed scans or artifact provenance until validated. See SECURITY.md for reporting.
