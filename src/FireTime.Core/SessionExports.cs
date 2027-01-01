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
    private static string Seconds(int? ms) => ms is int value ? (value / 1000m).ToString("0.000", Czech) : "";

    // Quote arbitrary local labels and prevent formula evaluation in spreadsheet clients.
    private static string CsvLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return "";
        if ("=+-@".Contains(label.TrimStart()[0])) label = "'" + label;
        return "\"" + label.Replace("\"", "\"\"") + "\"";
    }

    public static string ResultsCsv(IEnumerable<CompletedAttempt> attempts, bool simulation)
    {
        var csv = new StringBuilder("Pokus;Dráha;Dokončeno (ISO 8601);LP (s);PP (s);Výsledek (s);Zdroj;Režim;Pořadí;Označení;Model časomíry;Stav pokusu\r\n");
        foreach (var attempt in attempts)
        {
            var lanes = attempt.LaneResults ?? [new LaneMeasurement(attempt.Lane, attempt.LeftMilliseconds, attempt.RightMilliseconds, null)];
            foreach (var lane in lanes.OrderBy(lane => lane.Lane))
            {
                int rank = 1 + lanes.Count(other => other.ResultMilliseconds < lane.ResultMilliseconds);
                csv.Append(FormattableString.Invariant(
                    $"{attempt.Number};{lane.Lane};{attempt.FinishedAt:O};{Seconds(lane.LeftMilliseconds)};{Seconds(lane.RightMilliseconds)};{Seconds(lane.ResultMilliseconds)};{(simulation ? "Simulace" : "Časomíra")};{attempt.Mode};{rank};{CsvLabel(attempt.Label)};{CsvLabel(attempt.DeviceModel)};{(attempt.IsPartial ? "Neúplný" : "Dokončený")}\r\n"));
            }
        }
        return csv.ToString();
    }

    /// <summary>Opt-in protocol log; exclude OS exception details that may contain private paths.</summary>
    public static string DiagnosticsText(IEnumerable<SessionEvent> events, bool simulation, UiText? text = null)
    {
        text ??= new UiText();
        var log = new StringBuilder(text.Translate("FireTime — diagnostika") + "\r\n");
        log.Append(text.Translate(simulation ? "Zdroj: simulace" : "Zdroj: časomíra (pouze příjem)") + "\r\n");
        foreach (var entry in events)
        {
            string description = entry.Description.StartsWith("Chyba sériového portu:", StringComparison.Ordinal)
                ? text.Translate("Chyba sériového portu") : entry.LocalizedDescription(text);
            log.Append(FormattableString.Invariant(
                $"{entry.Timestamp:O}  {entry.Hex}  {description}\r\n"));
        }
        return log.ToString();
    }
}

