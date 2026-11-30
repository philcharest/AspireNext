using System.Security.Cryptography;
using AspireNext.Auditor.Providers;
using AspireNext.Auditor.Similarity;
using AspireNext.Server.Data;
using AspireNext.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AspireNext.Auditor;

public record AuditTarget(string SourceKey, string FilePath, string PublicUrl, int? ProductId);

public class AuditService(
    AppDbContext db,
    IEnumerable<IReverseImageSearchProvider> providers,
    IHttpClientFactory httpFactory,
    IOptions<AuditOptions> options,
    ILogger<AuditService> logger)
{
    public const string CandidateClient = "candidate-images";
    private const long MaxCandidateBytes = 15 * 1024 * 1024;
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly AuditOptions _options = options.Value;

    public async Task<AuditRun> RunAsync(CancellationToken ct)
    {
        var active = providers.Where(p => p.IsConfigured).ToList();
        var run = new AuditRun { ThresholdPercent = (decimal)_options.ThresholdPercent };
        db.AuditRuns.Add(run);
        await db.SaveChangesAsync(ct);

        try
        {
            if (active.Count == 0)
                throw new InvalidOperationException("No reverse-image-search provider is configured (set SerpApi:ApiKey).");

            foreach (var target in await DueTargetsAsync(ct))
            {
                ct.ThrowIfCancellationRequested();
                await AuditTargetAsync(run, target, active, ct);
            }

            run.Status = AuditRunStatus.Completed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Audit run {RunId} failed", run.Id);
            run.Status = AuditRunStatus.Failed;
            run.Error = ex.Message;
        }
        finally
        {
            run.CompletedUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(CancellationToken.None);
        }

        return run;
    }

    private async Task<List<AuditTarget>> DueTargetsAsync(CancellationToken ct)
    {
        var all = new List<AuditTarget>();

        if (!string.IsNullOrWhiteSpace(_options.Folder) && Directory.Exists(_options.Folder))
        {
            foreach (var file in Directory.EnumerateFiles(_options.Folder, "*", SearchOption.AllDirectories)
                         .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())))
            {
                var relative = Path.GetRelativePath(_options.Folder, file).Replace('\\', '/');
                var publicUrl = $"{_options.PublicBaseUrl?.TrimEnd('/')}/audit/{string.Join('/', relative.Split('/').Select(Uri.EscapeDataString))}";
                all.Add(new AuditTarget($"folder:{relative}", file, publicUrl, null));
            }
        }

        if (_options.AuditProducts && !string.IsNullOrWhiteSpace(_options.ProductImagesRoot))
        {
            var products = await db.Products.Where(p => p.ImageUrl != null).Select(p => new { p.Id, p.ImageUrl }).ToListAsync(ct);
            foreach (var p in products)
            {
                var file = Path.Combine(_options.ProductImagesRoot, p.ImageUrl!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(file))
                    all.Add(new AuditTarget($"product:{p.Id}", file, $"{_options.PublicBaseUrl?.TrimEnd('/')}{p.ImageUrl}", p.Id));
            }
        }

        var keys = all.Select(t => t.SourceKey).ToList();
        var known = await db.ImageAssets.Where(a => keys.Contains(a.SourceKey)).ToDictionaryAsync(a => a.SourceKey, ct);
        var recheckBefore = DateTime.UtcNow - _options.RecheckAfter;

        return all
            .Where(t => !known.TryGetValue(t.SourceKey, out var a) || a.LastAuditedUtc is null || a.LastAuditedUtc < recheckBefore)
            .OrderBy(t => known.TryGetValue(t.SourceKey, out var a) ? a.LastAuditedUtc : DateTime.MinValue)
            .Take(_options.MaxImagesPerRun)
            .ToList();
    }

    private async Task AuditTargetAsync(AuditRun run, AuditTarget target, List<IReverseImageSearchProvider> active, CancellationToken ct)
    {
        var bytes = await File.ReadAllBytesAsync(target.FilePath, ct);
        var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        using var original = Image.Load<Rgba32>(bytes);

        var asset = await db.ImageAssets.FirstOrDefaultAsync(a => a.SourceKey == target.SourceKey, ct);
        var changed = asset is not null && asset.Sha256 != sha;
        if (asset is null)
        {
            asset = new ImageAsset { SourceKey = target.SourceKey, FilePath = target.FilePath, Sha256 = sha };
            db.ImageAssets.Add(asset);
        }
        asset.FilePath = target.FilePath;
        asset.Sha256 = sha;
        asset.Width = original.Width;
        asset.Height = original.Height;
        asset.ProductId = target.ProductId;

        var result = new AuditResult { AuditRunId = run.Id, ImageAsset = asset };
        var scored = new List<AuditMatch>();
        var providerErrors = new List<string>();

        foreach (var provider in active)
        {
            run.ProviderCalls++;
            try
            {
                var candidates = await provider.SearchAsync(target.PublicUrl, ct);
                foreach (var candidate in candidates.Take(_options.MaxCandidatesPerImage))
                {
                    var percent = await ScoreAsync(original, candidate, ct);
                    if (percent is null) continue;
                    scored.Add(new AuditMatch
                    {
                        Provider = candidate.Provider,
                        MatchPercent = (decimal)Math.Round(percent.Value, 2),
                        ImageUrl = candidate.ImageUrl ?? candidate.ThumbnailUrl,
                        SourcePageUrl = candidate.PageUrl,
                        Title = candidate.Title,
                        Domain = candidate.Domain,
                    });
                }
                result.Providers = string.Join(",", result.Providers.Split(',', StringSplitOptions.RemoveEmptyEntries).Append(provider.Name));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "{Provider} failed for {Source}", provider.Name, target.SourceKey);
                providerErrors.Add($"{provider.Name}: {ex.Message}");
            }
        }

        // Keep every match over the threshold as evidence, plus the closest few for context.
        var threshold = (decimal)_options.ThresholdPercent;
        var ordered = scored.OrderByDescending(m => m.MatchPercent).ToList();
        result.Matches = [.. ordered.Where(m => m.MatchPercent >= threshold).Concat(ordered.Take(3)).Distinct()];
        result.HighestMatchPercent = ordered.FirstOrDefault()?.MatchPercent ?? 0;

        if (providerErrors.Count == active.Count)
        {
            result.Status = AuditResultStatus.Error;
            result.Error = string.Join(" | ", providerErrors);
        }
        else
        {
            result.Status = result.HighestMatchPercent >= threshold ? AuditResultStatus.Flagged : AuditResultStatus.Clear;
            asset.LastAuditedUtc = DateTime.UtcNow;
        }

        run.Results.Add(result);
        run.ImagesChecked++;
        if (result.Status == AuditResultStatus.Flagged) run.ImagesFlagged++;

        if (target.ProductId is { } productId && result.Status != AuditResultStatus.Error)
            await UpdateProductAsync(productId, result, changed, ct);

        await db.SaveChangesAsync(ct);
    }

    private async Task UpdateProductAsync(int productId, AuditResult result, bool imageChanged, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([productId], ct);
        if (product is null) return;

        var now = DateTime.UtcNow;
        product.HighestMatchPercent = result.HighestMatchPercent;

        // An admin-cleared product stays cleared until its image actually changes.
        if (result.Status == AuditResultStatus.Flagged && !(product.OriginalityStatus == OriginalityStatus.Cleared && !imageChanged))
        {
            product.OriginalityStatus = OriginalityStatus.Flagged;
            product.FlaggedUtc = now;
        }
        else
        {
            if (product.OriginalityStatus != OriginalityStatus.Cleared)
                product.OriginalityStatus = OriginalityStatus.Verified;
            product.FlaggedUtc = null;
            product.LastVerifiedUtc = now;
        }
    }

    private async Task<double?> ScoreAsync(Image<Rgba32> original, ImageCandidate candidate, CancellationToken ct)
    {
        foreach (var url in new[] { candidate.ImageUrl, candidate.ThumbnailUrl }.Where(u => !string.IsNullOrEmpty(u)).Distinct())
        {
            try
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                    continue;

                var http = httpFactory.CreateClient(CandidateClient);
                using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxCandidateBytes)
                    continue;

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var candidateImage = await Image.LoadAsync<Rgba32>(stream, ct);
                return ImageSimilarity.MatchPercent(original, candidateImage);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogDebug(ex, "Could not score candidate {Url}", url);
            }
        }

        return null;
    }
}
