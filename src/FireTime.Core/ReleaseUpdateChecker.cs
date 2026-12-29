// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FireTime.Core;

public enum UpdateChannel { Release = 0, PreRelease = 1 }

public enum UpdateStatus { Available, UpToDate, NoPublishedRelease, Unavailable, RateLimited, InvalidCurrentVersion }

public sealed record UpdateCheckResult(UpdateStatus Status, string? Version = null, Uri? ReleasePage = null);

/// <summary>Reads published FireTime releases only; never downloads or installs software.</summary>
public sealed class ReleaseUpdateChecker(HttpClient client)
{
    private const string Api = "https://api.github.com/repos/pataho/FireTime/releases";
    private const string Releases = "https://github.com/pataho/FireTime/releases/tag/";
    private const int PageSize = 100;
    private const int MaxPages = 10;

    // Preserve the existing default for profiles without an explicit channel choice.
    public static UpdateChannel DefaultChannel(string currentVersion) =>
        SemanticVersion.Parse(currentVersion)?.IsPrerelease == true ? UpdateChannel.PreRelease : UpdateChannel.Release;

    public async Task<UpdateCheckResult> CheckAsync(string currentVersion, UpdateChannel channel, CancellationToken cancellationToken = default)
    {
        var current = SemanticVersion.Parse(currentVersion);
        if (current is null) return new(UpdateStatus.InvalidCurrentVersion);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var token = deadline.Token;
        SemanticVersion? newest = null;
        string? newestTag = null;
        try
        {
            // The latest-release endpoint omits prereleases. Compare the actual tags
            // rather than trusting publication order. Never follow URLs from the response.
            for (int page = 1; page <= MaxPages; page++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{Api}?per_page={PageSize}&page={page}");
                request.Headers.UserAgent.ParseAdd("FireTime-UpdateCheck/1.0");
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await client.SendAsync(request, token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.TooManyRequests ||
                    (response.StatusCode == HttpStatusCode.Forbidden &&
                     (response.Headers.Contains("Retry-After") ||
                      (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0")))))
                    return new(UpdateStatus.RateLimited);
                if (!response.IsSuccessStatusCode) return new(UpdateStatus.Unavailable);

                await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
                var list = document.RootElement;
                if (list.ValueKind != JsonValueKind.Array) return new(UpdateStatus.Unavailable);
                foreach (var entry in list.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object ||
                        !entry.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                        !entry.TryGetProperty("prerelease", out var prerelease) ||
                        prerelease.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                        !entry.TryGetProperty("tag_name", out var tagValue) || tagValue.ValueKind != JsonValueKind.String)
                        continue;
                    string tag = tagValue.GetString()!;
                    var candidate = SemanticVersion.Parse(tag);
                    if (candidate is null || (channel != UpdateChannel.PreRelease && (candidate.IsPrerelease || prerelease.GetBoolean())))
                        continue;
                    if (newest is null || candidate.CompareTo(newest) > 0)
                    {
                        newest = candidate;
                        newestTag = tag;
                    }
                }
                if (list.GetArrayLength() < PageSize) break;
                // Don't claim "up to date" based on a truncated release list.
                if (page == MaxPages) return new(UpdateStatus.Unavailable);
            }
            if (newest is null || newestTag is null) return new(UpdateStatus.NoPublishedRelease);
            return newest.CompareTo(current) > 0
                ? new(UpdateStatus.Available, newestTag.TrimStart('v'), new Uri(Releases + Uri.EscapeDataString(newestTag)))
                : new(UpdateStatus.UpToDate, newestTag.TrimStart('v'));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(UpdateStatus.Unavailable);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            return new(UpdateStatus.Unavailable);
        }
    }

    private sealed record SemanticVersion(string[] Numbers, string[] Prerelease)
    {
        private static readonly Regex Pattern = new(
            @"\Av?(?<major>0|[1-9][0-9]*)\.(?<minor>0|[1-9][0-9]*)\.(?<patch>0|[1-9][0-9]*)(?:-(?<pre>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z",
            RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

        public bool IsPrerelease => Prerelease.Length != 0;

        public static SemanticVersion? Parse(string text)
        {
            if (text.Length > 256) return null;
            var match = Pattern.Match(text);
            if (!match.Success) return null;
            string[] pre = match.Groups["pre"].Success ? match.Groups["pre"].Value.Split('.') : [];
            if (pre.Any(id => IsNumeric(id) && id.Length > 1 && id[0] == '0')) return null;
            return new([match.Groups["major"].Value, match.Groups["minor"].Value, match.Groups["patch"].Value], pre);
        }

        private static bool IsNumeric(string value) => value.All(c => c is >= '0' and <= '9');

        private static int CompareNumeric(string left, string right) =>
            left.Length != right.Length ? left.Length.CompareTo(right.Length) : string.CompareOrdinal(left, right);

        public int CompareTo(SemanticVersion other)
        {
            for (int i = 0; i < Numbers.Length; i++)
            {
                int comparison = CompareNumeric(Numbers[i], other.Numbers[i]);
                if (comparison != 0) return comparison;
            }
            if (!IsPrerelease || !other.IsPrerelease)
                return other.IsPrerelease.CompareTo(IsPrerelease);
            for (int i = 0; i < Math.Min(Prerelease.Length, other.Prerelease.Length); i++)
            {
                string left = Prerelease[i], right = other.Prerelease[i];
                bool leftNumeric = IsNumeric(left), rightNumeric = IsNumeric(right);
                int comparison = leftNumeric && rightNumeric ? CompareNumeric(left, right)
                    : leftNumeric != rightNumeric ? rightNumeric.CompareTo(leftNumeric)
                    : string.CompareOrdinal(left, right);
                if (comparison != 0) return comparison;
            }
            return Prerelease.Length.CompareTo(other.Prerelease.Length);
        }
    }
}
