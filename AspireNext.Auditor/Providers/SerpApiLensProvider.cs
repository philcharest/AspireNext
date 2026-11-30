using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AspireNext.Auditor.Providers;

// SerpAPI's Google Lens engine: https://serpapi.com/google-lens-api. Returns visually similar web images.
public class SerpApiLensProvider(HttpClient http, IOptions<SerpApiOptions> options) : IReverseImageSearchProvider
{
    public string Name => "serpapi-google-lens";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public async Task<IReadOnlyList<ImageCandidate>> SearchAsync(string publicImageUrl, CancellationToken ct)
    {
        var url = "https://serpapi.com/search.json?engine=google_lens" +
                  $"&url={Uri.EscapeDataString(publicImageUrl)}&api_key={Uri.EscapeDataString(options.Value.ApiKey!)}";

        using var response = await http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

        if (doc.RootElement.TryGetProperty("error", out var error))
            throw new InvalidOperationException($"SerpAPI error: {error.GetString()}");

        if (!doc.RootElement.TryGetProperty("visual_matches", out var matches))
            return [];

        return matches.EnumerateArray().Select(m => new ImageCandidate(
            Name,
            Str(m, "image"),
            Str(m, "thumbnail"),
            Str(m, "link"),
            Str(m, "title"),
            Str(m, "source"))).ToList();
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
