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
}
