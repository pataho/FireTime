# Code signing policy

FireTime is an independent open-source desktop application maintained by [Patrik Horák](https://github.com/pataho). Official source code and releases are available at [github.com/pataho/FireTime](https://github.com/pataho/FireTime) and [GitHub Releases](https://github.com/pataho/FireTime/releases).

## Signing status

Current public Windows builds are unsigned. FireTime is preparing an application to the SignPath Foundation open-source signing program. If accepted and configured, the intended attribution for signed releases is: Free code signing provided by SignPath.io, certificate by SignPath Foundation. No existing release is represented as signed by SignPath, and the signing service is not yet configured.

## Roles and release approval

- **Author and maintainer:** [Patrik Horák (pataho)](https://github.com/pataho).
- **Reviewers:** the maintainer, who reviews proposed contributions before integration; any future authorized reviewers will be identified in this policy.
- **Signing approver:** the maintainer, subject to SignPath's onboarding and approval requirements. Signing requests for official releases will require explicit approval.

The project uses protected release and development branches. Proposed changes are reviewed through pull requests; the maintainer explicitly approves official release integration and publication. As a condition of participation, authorized contributors and signing approvers must use multi-factor authentication on GitHub and SignPath.

If SignPath is approved, the project intends to use GitHub-hosted CI, enforce the trusted source and version of signing artifacts, and restrict release signing to approved workflows. The Windows application executable and the installer are intended to be signed before packaging/publishing their corresponding final artifacts and generating SHA-256 checksums. Signing credentials must not be stored in the repository or exposed to untrusted pull request workflows. Signing will not bypass the existing release approval and CI gates.

## Privacy

FireTime does not send information to networked services unless the user explicitly initiates a relevant network operation.

- **Local data:** timing measurements, result histories, optional team/attempt labels, device configuration and application preferences are processed locally. Results and settings are stored on the user's device. Diagnostic logs are displayed locally; exporting results or diagnostic data writes to a destination selected by the user. Simulation results are kept in memory.
- **No telemetry:** FireTime has no built-in analytics, advertising, automatic telemetry or remote upload of timing results. There is no required FireTime account or backend.
- **Updates:** when the user explicitly checks for updates, FireTime requests public release information from the GitHub API using HTTPS. This request does not include timing results, team labels or diagnostic logs. As with other web requests, GitHub may receive ordinary connection/request information, such as the IP address and user-agent. Opening project or release links is also user-initiated and uses the system browser. See [GitHub's privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).
- **Control:** users decide what local data to export or share. See the [installation and removal guide](docs/installation.md) for local settings and history. Removing or purging the application may retain result archives and exports so users do not inadvertently lose them.
- **Signing:** the proposed signing integration concerns release build artifacts, not users' timing data. It does not require installing a signing client or creating a SignPath account to operate FireTime.

Questions about release authenticity, security or privacy can be directed to the maintainer through the [project's security contact instructions](SECURITY.md). Do not include private logs, personal information or credentials in public issues.

This policy describes the current application and the proposed signing process; it will be updated if either changes.
