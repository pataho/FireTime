# One-off legacy release maintenance

The repository owner requested supplementation of the three pre-license releases and cleanup of redundant CI artifacts/merged working branches. This workflow does not modify existing Git tags, binary assets, original checksums, release status, visibility, or main branch protection.

1. Merge the reviewed PR, then open Actions → Legacy release maintenance (one-off) → Run workflow, branch main.
2. First run with both inputs unchecked (read-only dry run). The prepare job downloads each original portable asset, verifies its audited SHA256, reads its published dependency manifest without executing binaries, retrieves the exact NuGet versions, and uses the existing legal-notice collector. It creates a separate review artifact containing three ZIP supplements and their SHA256 files.
3. Review the supplement contents and planned cleanup. Run again with apply checked, cleanup unchecked to attach supplements alone, or with both checked to also remove the approved obsolete assets and branches.
4. The publish job verifies tag SHAs, original asset digests and the uploaded supplement digests; it appends license information to existing release notes. It refuses to overwrite different assets. Cleanup runs only after a successful publication job, and rechecks merged PR heads and the exact allowlisted artifact IDs. It preserves all official release assets, release tags, main, release/0.1, the four release workflow runs and the latest audited main run. Newer artifacts are excluded.
5. After success, remove this one-off workflow and maintenance files in a follow-up PR, retaining LEGACY_RELEASES.md and the separate supplements on GitHub Releases.

The exact Inno Setup version 6.7.1 was observed in the original alpha.1 release workflow 52357323003 and alpha.2 release workflow 52360975963 Windows job logs. Its license document is preserved from the upstream tag is-6_7_1. The installer used the same Windows publish directory as the portable archive. For a NuGet package that is not already reviewed, or whose matching legal material is missing, the prepare step fails before uploading anything.

The plan captures 504 specific build-artifact IDs from the 2026-12-29 audit and four exact merged-branch heads. It is intentionally not a general-purpose garbage collector. If a target has changed, the workflow stops rather than guessing. Retry after resolving errors; it skips already removed targets and verifies existing identical supplements.
