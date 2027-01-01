# Security maintenance

Tracked in #82. The published 0.2.0 assets are unchanged.

The initial security workflow adds C# CodeQL (no-build analysis), dependency review for pull requests and offline zizmor workflow analysis. All jobs use GitHub-hosted runners and scoped permissions. Review the initial results before requiring these checks in branch protection. CodeQL no-build analysis may have reduced coverage of generated code. Verify that default CodeQL setup does not conflict with advanced setup.

Existing NuGet audit covers transitive dependencies and warnings are treated as errors in project settings; confirm restore logs and runtime-specific coverage. Dependabot checks NuGet and Actions weekly. Review updates manually and refresh all affected locks.

Maintainer settings to verify: dependency graph, Dependabot alerts and security updates, secret scanning and push protection, private vulnerability reporting, branch protection, runner isolation. Do not execute untrusted fork code on self-hosted runners.

Remaining work: Scorecard, secret-scanning gap assessment, SBOM of actual packaged payloads, Grype and release attestations. No claim of completed scans or artifact provenance until validated. See SECURITY.md for reporting.
