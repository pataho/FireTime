# Localization

Alpha.6 introduces Czech (default) and English (UK number formatting). Open Settings > Application > Application language (Nastavení > Aplikace > Jazyk aplikace) and select Čeština or English. The preference is saved immediately, but the UI changes only when FireTime next launches. This avoids disrupting an active timer session or open displays. Finish measurements before restarting. Existing settings without a language and unknown language codes fall back to Czech.

The `UiText` catalog in FireTime.Core uses Czech source strings as fallback keys. Desktop code uses `L.T` for static text and `L.F` for interpolated text (keep the composite placeholders and format specifiers identical). Diagnostic messages retain their template/arguments so the selected language can render them without changing raw data. Never use translated labels as internal IDs. Native system file chooser chrome and operating-system exception details use the OS language.

To extend localization, add a supported language code, culture and catalog to UiText, update the selector, supply translations for every key and extend the format/persistence tests. No protocol parsing or data migration should depend on language. Timer-defined L/P/C channel names, user labels, device model identifiers, integer milliseconds, history and the CSV schema/content remain unchanged. The diagnostic TXT export localizes explanatory text, not HEX or ISO timestamps.

## Manual acceptance

- Test first launch and upgrade from Alpha.5; default Czech, select English, restart, switch back and restart. Check persistence and that saving the choice during simulation or serial listening does not stop or reset a session.
- In both themes and languages, visit all screens and dialogs, simulate all six modes, open each display, verify preparation, running values, captured times, error and target statuses. Test resizing, long labels and 100–200% scaling.
- Check stored/archived results, edits and labels, date ordering, CSV equivalence and diagnostic TXT (raw bytes unchanged, private OS details omitted).
- Run protocol/core checks and desktop CI. Automated checks are not a substitute for physical and visual acceptance.

## Alpha.6 acceptance — 2026-12-30

The maintainer confirmed the manual Alpha.6 check, including operation of virtual displays on a 4K monitor, and approved the pre-release. [Integrated Windows and Linux CI](https://github.com/pataho/FireTime/actions/runs/52743438964) passed. Detailed mixed-DPI, Linux desktop, upgrade and physical serial scenarios that were not individually recorded remain tracked for beta/RC.
