# Installation and complete removal

FireTime builds self-contained Windows x64 and Debian/Ubuntu amd64 packages. The .NET SDK/runtime does not need to be installed separately. Approved releases include installers, portable archives and SHA256SUMS.txt on the [releases page](https://github.com/pataho/FireTime/releases). This guide covers stable 0.2.0; obtain published builds from Releases. Packages are currently unsigned; Windows SmartScreen may warn.

## License notices

Packages built from the licensed source revision include `LICENSE`, `NOTICE`, `ADDITIONAL_TERMS.md` and `TRADEMARKS.md` alongside the application. On Debian/Ubuntu, the package also installs `/usr/share/doc/firetime/copyright`. Earlier alpha packages were built before these notices were introduced. See the [historical release license grant](../LEGACY_RELEASES.md) and each historical release's published supplementary license bundle; the original binaries and checksums remain unchanged.

Obtain corresponding FireTime source from the repository at the release tag or exact build revision. Third-party components retain their own licenses. The `THIRD_PARTY_NOTICES.md` index and `third-party/` directory accompany the application; CI also records the exact resolved package versions and copies their supplied notices. For a manually published standard (non-single-file) build, run `python packaging/collect-third-party-notices.py --publish-dir <publish-directory>` from the repository root before redistributing the binaries. The Windows installer build instead captures the actual SDK bundle dependency manifest before bundling and passes it via `--deps-file`.

## Verify downloads

Compare downloaded files against the release's `SHA256SUMS.txt` using `Get-FileHash -Algorithm SHA256` on Windows or `sha256sum -c SHA256SUMS.txt --ignore-missing` on Linux. Checksums detect corruption; they do not replace release signing.

## Windows

Download the Windows installer from the release page. Run FireTime-<version>-win-x64-setup.exe. Installation is per Windows user, defaults to `%LOCALAPPDATA%\Programs\FireTime`, and does not require administrator privileges. The Start menu entry and optional desktop shortcut use FireTime's icon. Starting with alpha.4, the installed layout is:

```text
FireTime/
  FireTime.exe           # Self-contained .NET single-file executable
  licenses/              # FireTime and third-party legal documents
  unins000.exe           # Uninstaller (plus its data files)
```

Launch `FireTime.exe` directly or via the Start menu/desktop shortcut. The Windows installer uses Microsoft's [single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/) without trimming or a custom launcher. The .NET host extracts native libraries into its per-user `%TEMP%/.net` cache on first launch; this cache is outside the installation directory and may remain after uninstall. Portable ZIPs and Linux packages retain their existing layouts. The license index and its relative links remain together under `licenses/`.

Close FireTime before installing a newer version. Install over the existing installation; do **not** uninstall first if you want to keep preferences. The installer uses a stable product ID. Upgrading from alpha.3 migrates the former flat layout using an explicit inventory of known alpha.3 paths; unknown files and nonempty directories are deliberately preserved. The intermediate unpublished alpha.4 `app/` preview layout is also migrated using an exact file inventory. Older builds may leave residual files not present in the alpha.3 inventory. The installer does not migrate or delete user settings, result archives or exports. FireTime migrates supported archive schemas on load/save; back up the archive before first launch.

To completely uninstall, close FireTime and select FireTime in **Settings → Apps → Installed apps → Uninstall**. This removes the installed application, shortcuts, uninstall registration, `%LOCALAPPDATA%\FireTime\settings.json` and orphaned preference-write temporary files, then removes the settings directory if empty. Other files (including manually saved exports and the live `results.json` archive) are not deleted.

## Debian and Ubuntu (amd64)

The same `.deb` targets Debian 12 and 13, and Ubuntu 22.04, 24.04 and 26.04 LTS. The package declares alternative ICU and OpenSSL dependencies so APT selects the versions available in the distribution. No separate Ubuntu build is required.

Download the `.deb` from the release page and install it (substitute the filename for the version you downloaded):

```bash
sudo apt install ./FireTime-0.2.0-linux-amd64.deb
```

APT resolves desktop and native .NET dependencies. Launch FireTime from the application menu or run `firetime`. Serial permissions may require membership in the `dialout` group; the package does not change account permissions.

Install a newer .deb with APT to upgrade without losing preferences.

### Serial port permissions on Linux

If access is denied, check the device permissions (`ls -l /dev/ttyUSB0`, replacing the path with your actual port) and active groups (`id`). On Debian/Ubuntu, if the device belongs to `dialout`, run:

```bash
sudo usermod -aG dialout "$USER"
```

Fully log out and back in (or reboot), then verify `id` includes `dialout`. Launch FireTime normally, not with `sudo`. If permissions are correct, check whether another application holds the port. Do not make serial devices globally writable.

### Complete uninstall

Close all FireTime windows. Run as the regular desktop user, **without sudo**:

```bash
firetime-uninstall
```

The helper asks for confirmation, authenticates sudo, removes that user's preferences, then invokes APT purge with its normal transaction confirmation. If APT removal is cancelled or fails, preferences already removed are not restored. The helper does not autoremove shared dependencies or change group memberships.

For installations where sudo is not available, or installations shared by several users, each user can run the following command before the administrator removes the package:

```bash
firetime --purge-settings
# Then as administrator:
sudo apt purge firetime
```

The cleanup command resolves exactly the same per-user configuration path as the application (normally `~/.config/FireTime/settings.json`, respecting XDG_CONFIG_HOME). It deletes only the settings file and orphaned atomic-write files, then removes the directory if empty. It refuses cleanup while another FireTime instance is detected. Exported files and the live `results.json` archive are not removed.

Plain apt remove/purge removes the package, launcher and desktop integration, but deliberately does not walk users' homes. On a shared machine each user is responsible for their own preferences; the helper cannot erase another user's data or a different XDG profile. No system-wide configuration is currently created.

## Validation

CI compiles the standard preview artifacts and the installers after regression checks. Windows tests cover upgrade from the checksum-verified published alpha.3 installer, clean installation, the root executable and shortcut layout, native library extraction and noninteractive runtime smoke checks, reinstallation without changing settings, and uninstall preserving result archives and user exports while removing the application and settings. Debian 12/13 and Ubuntu 22.04/24.04/26.04 LTS container tests exercise dependency installation, package reinstallation, default and custom XDG cleanup, idempotent cleanup and package purge. The owner confirmed alpha.4 Windows single-file installation, application operation and physical timer communication. Integrated alpha.5 CI also passed (run 52719376604). Beta.1 CI checked upgrades from Alpha.6. Beta.2 CI checks upgrades from the checksum-pinned published Beta.1 Windows installer and Linux DEB, preserving settings and results. RC.1 CI checks upgrades from checksum-pinned Beta.2 packages. Stable CI checks upgrades from checksum-pinned RC.1 packages. The maintainer confirmed native Windows installation/upgrade/uninstall and Linux installation/uninstallation with normal-user serial access on prior builds. Native Linux upgrades and Windows code signing remain deferred; exact OS/DPI matrix and RC-specific physical acceptance are not implied. See [desktop validation](desktop-validation.md).

## Local result sessions

The application stores the active competition/training and past nonempty sessions in the same local `results.json` file. Beta.1 reads result schemas 1–3 and writes schema 4 on successful save, preserving earlier history. Schema 4 adds explicit partial-attempt status and preserves deleted attempt numbers; missing lanes are not stored as times. Earlier records without device metadata remain unknown. Older builds may not read the newer schema; retain a backup before upgrading or downgrading. Individual grouped attempts can be deleted from active and archived results only after confirmation; a failed write preserves the original record. Clearing current history preserves previous archived sessions; deleting a selected archived session requires confirmation and leaves other sessions unchanged; CSV exports remain independent of this archive.


### RC.1 result and export behavior

Automatic live captures use a single background archive writer. The saving indicator remains visible until the current snapshot has been committed; new captures coalesce into the next snapshot. Normal disconnect and close wait for pending writes. A forced process termination before the saving indicator disappears may lose not-yet-committed captures; do not terminate FireTime during saving. Confirmed edits still commit before modifying history.

CSV retains all previous columns in order and appends `Stav pokusu` (`Dokončený` or `Neúplný`). Ranks compare only exported captured lanes, never missing lanes. Consumers requiring an exact column count must accept the extra final column. CSV/TXT exports write and flush a temporary local file before replacing the destination; a failed write preserves the previous export.


### Automatic results backups and recovery

Every successful archive save keeps a local recovery copy `results.json.bak` of the preceding valid archive (on first save, the initial archive). FireTime also retains the first recovery point of each UTC day in `results.json.backups/YYYY-MM-DD.json`, with up to seven dated copies under ordinary conditions. Copies include active and archived sessions with exact captured times. The application does not automatically restore or replace an unreadable archive. A backup write failure blocks replacing the current archive, so new results remain in memory and can be exported to CSV; retry after fixing free space/permissions.

To restore: **close FireTime**, copy the entire data directory to a safe separate location, preserve the current `results.json` under a different name, then **copy** a chosen `results.json.bak` or dated backup into place as `results.json`. Start FireTime and verify the active session and archive contents before connecting the timer. Do not overwrite or move the only copy of a backup. Choose the recovery point deliberately: changes after that snapshot are not included. Uninstallation preserves results and their recovery copies. These are local same-disk recovery copies, not off-device backups; copy them to separate storage for protection against disk loss. Deleted results may remain in retained backups until they rotate, so handle backup files like the original competition data.
