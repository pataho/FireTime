// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Globalization;
using System.Text;

namespace FireTime.Core;

/// <summary>Exports snapshots without modifying or interpreting captured results.</summary>
public static class SessionExports
{
    private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
    private static string Seconds(int ms) => (ms / 1000m).ToString("0.000", Czech);

    public static string ResultsCsv(IEnumerable<CompletedAttempt> attempts, bool simulation)
    {
        var csv = new StringBuilder("Pokus;Dráha;Dokončeno (ISO 8601);LP (s);PP (s);Výsledek (s);Zdroj\r\n");
        foreach (var attempt in attempts)
        {
            csv.Append(FormattableString.Invariant(
                $"{attempt.Number};{attempt.Lane};{attempt.FinishedAt:O};{Seconds(attempt.LeftMilliseconds)};{Seconds(attempt.RightMilliseconds)};{Seconds(attempt.ResultMilliseconds)};{(simulation ? "Simulace" : "Časomíra")}\r\n"));
        }
        return csv.ToString();
    }

    /// <summary>Opt-in protocol log; exclude OS exception details that may contain private paths.</summary>
    public static string DiagnosticsText(IEnumerable<SessionEvent> events, bool simulation)
    {
        var log = new StringBuilder("FireTime — diagnostika\r\n");
        log.Append(simulation ? "Zdroj: simulace\r\n" : "Zdroj: časomíra (pouze příjem)\r\n");
        foreach (var entry in events)
        {
            string description = entry.Description.StartsWith("Chyba sériového portu:", StringComparison.Ordinal)
                ? "Chyba sériového portu" : entry.Description;
            log.Append(FormattableString.Invariant(
                $"{entry.Timestamp:O}  {entry.Hex}  {description}\r\n"));
        }
        return log.ToString();
    }
}
