// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Net;
using System.Text;
using System.Text.Json;
using FireTime.Core;

internal static class UpdateChecks
{
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    private static object Release(string tag, bool prerelease = true, bool draft = false) =>
        new { tag_name = tag, prerelease, draft, html_url = "https://example.invalid/untrusted" };

    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
    };

    private static async Task<UpdateCheckResult> WithResponse(string version, Func<HttpResponseMessage> response, UpdateChannel channel = UpdateChannel.PreRelease)
    {
        using var client = new HttpClient(new Handler((request, _) =>
        {
            Check(request.Method == HttpMethod.Get &&
                request.RequestUri?.AbsoluteUri == "https://api.github.com/repos/pataho/FireTime/releases?per_page=100&page=1",
                "Only the public FireTime releases endpoint is requested");
            Check(request.Headers.Authorization is null && request.Headers.UserAgent.Count == 1,
                "Update requests use a user agent and no token");
            return Task.FromResult(response());
        }));
        return await new ReleaseUpdateChecker(client).CheckAsync(version, channel);
    }

    internal static async Task RunAsync()
    {
        Check(ReleaseUpdateChecker.DefaultChannel("0.2.0-alpha.4+abc") == UpdateChannel.PreRelease &&
            ReleaseUpdateChecker.DefaultChannel("0.2.0") == UpdateChannel.Release &&
            ReleaseUpdateChecker.DefaultChannel("unknown") == UpdateChannel.Release, "Default channel follows build when not explicitly selected");
        var result = await WithResponse("0.2.0-alpha.4+abc123", () => Json(new[]
        {
            Release("v0.2.0-alpha.9"), Release("v0.2.0-alpha.10"), Release("v0.2.0-alpha.3"),
            Release("v99.0.0", draft: true), Release("not-a-version"), Release("v0.2.0-alpha.01")
        }));
        Check(result is { Status: UpdateStatus.Available, Version: "0.2.0-alpha.10" } &&
            result.ReleasePage?.AbsoluteUri == "https://github.com/pataho/FireTime/releases/tag/v0.2.0-alpha.10",
            "Numeric prerelease comparison, unordered releases, ignore drafts/invalid tags and untrusted links");

        result = await WithResponse("0.2.0-alpha.4", () => Json(new[] { Release("v0.2.0-alpha.4+another") }));
        Check(result.Status == UpdateStatus.UpToDate && result.ReleasePage is null, "Build metadata is not precedence");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[] { Release("v0.2.0-alpha.3") }));
        Check(result.Status == UpdateStatus.UpToDate, "Development build is never offered a downgrade");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[] { Release("v0.2.0", false) }));
        Check(result.Status == UpdateStatus.Available, "Stable release outranks same-version prerelease");
        result = await WithResponse("0.2.0", () => Json(new[]
        {
            Release("v0.3.0-alpha.1"), Release("v0.2.1", false), Release("v0.4.0", true),
            Release("v0.5.0-beta.1", false)
        }), UpdateChannel.Release);
        Check(result is { Status: UpdateStatus.Available, Version: "0.2.1" }, "Release channel only offers stable releases");
        result = await WithResponse("0.2.0", () => Json(new[]
        {
            Release("v0.3.0-alpha.1"), Release("v0.2.1", false)
        }), UpdateChannel.PreRelease);
        Check(result is { Status: UpdateStatus.Available, Version: "0.3.0-alpha.1" },
            "Stable build can explicitly opt into prereleases");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[]
        {
            Release("v0.3.0-alpha.1"), Release("v0.1.0", false)
        }), UpdateChannel.Release);
        Check(result is { Status: UpdateStatus.UpToDate, Version: "0.1.0", ReleasePage: null },
            "Prerelease build can opt into stable releases without offering a downgrade");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[]
        {
            Release("v0.3.0-alpha.1"), Release("v0.2.0", false)
        }), UpdateChannel.Release);
        Check(result is { Status: UpdateStatus.Available, Version: "0.2.0" },
            "Release channel on alpha finds newer stable version");
        result = await WithResponse("0.2.0", () => Json(new[]
        {
            Release("v0.3.0-alpha.1"), Release("v0.3.0", false)
        }), UpdateChannel.PreRelease);
        Check(result is { Status: UpdateStatus.Available, Version: "0.3.0" },
            "Prerelease channel includes stable releases");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[]
        {
            Release("v0.2.0-alpha.4.1"), Release("v0.2.0-alpha.beta"), Release("v0.2.0-alpha.99999999999999999999")
        }));
        Check(result.Version == "0.2.0-alpha.beta", "SemVer compares identifiers without integer overflow");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new[] { Release("v0.2.0-alpha.4.1") }));
        Check(result.Status == UpdateStatus.Available, "Additional prerelease identifier has higher precedence");
        result = await WithResponse("0.2.0", () => Json(Array.Empty<object>()));
        Check(result.Status == UpdateStatus.NoPublishedRelease, "Empty release list");
        result = await WithResponse("0.2.0", () => Json(new[] { Release("v0.3.0-alpha.1") }), UpdateChannel.Release);
        Check(result.Status == UpdateStatus.NoPublishedRelease, "No stable release yet");
        result = await WithResponse("0.2.0-alpha.4", () => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        Check(result.Status == UpdateStatus.RateLimited, "HTTP rate limiting");
        result = await WithResponse("0.2.0-alpha.4", () =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
            return response;
        });
        Check(result.Status == UpdateStatus.RateLimited, "GitHub primary rate limit");
        result = await WithResponse("0.2.0-alpha.4", () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        Check(result.Status == UpdateStatus.Unavailable, "Unavailable server");
        result = await WithResponse("0.2.0-alpha.4", () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{malformed")
        });
        Check(result.Status == UpdateStatus.Unavailable, "Malformed JSON");
        result = await WithResponse("0.2.0-alpha.4", () => Json(new { error = "Unexpected response" }));
        Check(result.Status == UpdateStatus.Unavailable, "Unexpected JSON shape");

        using var offline = new HttpClient(new Handler((_, _) => throw new HttpRequestException("offline")));
        Check((await new ReleaseUpdateChecker(offline).CheckAsync("0.2.0-alpha.4", UpdateChannel.PreRelease)).Status == UpdateStatus.Unavailable,
            "Offline requests fail gracefully");
        using var timedOut = new HttpClient(new Handler((_, _) => throw new OperationCanceledException("timeout")));
        Check((await new ReleaseUpdateChecker(timedOut).CheckAsync("0.2.0-alpha.4", UpdateChannel.PreRelease)).Status == UpdateStatus.Unavailable,
            "Timeout fails gracefully");
        using var noRequests = new HttpClient(new Handler((_, _) => throw new InvalidOperationException("Unexpected network request")));
        Check((await new ReleaseUpdateChecker(noRequests).CheckAsync("unknown", UpdateChannel.Release)).Status == UpdateStatus.InvalidCurrentVersion,
            "Invalid local version does not contact GitHub");

        int pages = 0;
        using var paged = new HttpClient(new Handler((request, _) =>
        {
            pages++;
            Check(request.RequestUri?.Query == $"?per_page=100&page={pages}", "Pagination uses the fixed endpoint");
            return Task.FromResult(pages == 1
                ? Json(Enumerable.Repeat(Release("v0.2.0-alpha.1"), 100).ToArray())
                : Json(new[] { Release("v0.2.0-alpha.5") }));
        }));
        Check((await new ReleaseUpdateChecker(paged).CheckAsync("0.2.0-alpha.4", UpdateChannel.PreRelease)).Version == "0.2.0-alpha.5" && pages == 2,
            "Compare versions across pages");

        using var cancellation = new CancellationTokenSource();
        using var canceled = new HttpClient(new Handler((_, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Expected cancellation");
        }));
        try
        {
            await new ReleaseUpdateChecker(canceled).CheckAsync("0.2.0-alpha.4", UpdateChannel.PreRelease, cancellation.Token);
            throw new InvalidOperationException("Expected caller cancellation");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
