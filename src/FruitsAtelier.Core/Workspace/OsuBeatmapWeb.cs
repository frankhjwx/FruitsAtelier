using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FruitsAtelier.Core;

internal sealed class OsuBeatmapWeb(HttpClient? client)
{
    private static readonly HttpClient anonymous = new(new HttpClientHandler
    {
        UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All
    });
    private readonly SemaphoreSlim gate = new(1);
    private DateTimeOffset nextRequest;

    public async Task<Dictionary<long, string>> Checksums(long setId, CancellationToken token)
    {
        byte[] page = await Get($"beatmapsets/{setId}", "text/html", 8 * 1024 * 1024, token, cacheable: true);
        string html = Encoding.UTF8.GetString(page);
        var tag = Regex.Match(html, """<script\b[^>]*\bid\s*=\s*["']json-beatmapset["'][^>]*>""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        int start = tag.Index + tag.Length;
        int end = html.IndexOf("</script>", start, StringComparison.OrdinalIgnoreCase);
        if (!tag.Success || end < 0) throw new InvalidDataException();
        using var data = JsonDocument.Parse(html.AsMemory(start, end - start));
        var set = data.RootElement;
        if (set.GetProperty("id").GetInt64() != setId) throw new InvalidDataException();
        var hashes = new Dictionary<long, string>();
        foreach (var map in set.GetProperty("beatmaps").EnumerateArray())
        {
            if (map.TryGetProperty("deleted_at", out var deleted) && deleted.ValueKind != JsonValueKind.Null
                || map.TryGetProperty("convert", out var convert) && convert.GetBoolean()
                || !map.TryGetProperty("checksum", out var hash) || hash.GetString() is not { Length: 32 } md5
                || !md5.All(char.IsAsciiHexDigit)) continue;
            if (!hashes.TryAdd(map.GetProperty("id").GetInt64(), md5.ToUpperInvariant())) throw new InvalidDataException();
        }
        return hashes;
    }

    public Task<byte[]> Download(long id, CancellationToken token)
        => Get($"osu/{id}", "text/plain", OsuBeatmapReader.MaximumFileBytes, token);

    private async Task<byte[]> Get(string path, string accept, int limit, CancellationToken token, bool cacheable = false)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var delay = nextRequest - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.FromSeconds(2)) throw new HttpRequestException();
            if (delay > TimeSpan.Zero) await Task.Delay(delay, token).ConfigureAwait(false);
            // Once sent, finish a public page so scrolling back can reuse it. Waiting requests remain cancellable.
            using var budget = cacheable ? new CancellationTokenSource() : CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(15));
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://osu.ppy.sh/" + path);
            request.Headers.UserAgent.ParseAdd("FruitsAtelier (+https://github.com/frankhjwx/FruitsAtelier)");
            request.Headers.Accept.ParseAdd(accept);
            token.ThrowIfCancellationRequested();
            nextRequest = DateTimeOffset.UtcNow.AddSeconds(1);
            using var response = await (client ?? anonymous).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable)
            {
                var retry = response.Headers.RetryAfter;
                var now = DateTimeOffset.UtcNow;
                nextRequest = retry?.Date ?? now.Add(retry?.Delta ?? TimeSpan.FromMinutes(2));
                if (nextRequest < now.AddSeconds(30)) nextRequest = now.AddSeconds(30);
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token).ConfigureAwait(false);
            using var result = new MemoryStream();
            byte[] buffer = new byte[16384];
            int read;
            while ((read = await stream.ReadAsync(buffer, budget.Token).ConfigureAwait(false)) > 0)
            {
                if (result.Length + read > limit) throw new InvalidDataException();
                result.Write(buffer, 0, read);
            }
            return result.ToArray();
        }
        finally { gate.Release(); }
    }
}
