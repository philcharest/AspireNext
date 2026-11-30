namespace AspireNext.Auditor.Providers;

public record ImageCandidate(
    string Provider,
    string? ImageUrl,
    string? ThumbnailUrl,
    string? PageUrl,
    string? Title,
    string? Domain);

// One source of "this image looks like these web images". Add Bing Visual Search / TinEye / Google
// Vision Web Detection by implementing this and registering it in Program.cs.
public interface IReverseImageSearchProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<IReadOnlyList<ImageCandidate>> SearchAsync(string publicImageUrl, CancellationToken ct);
}
