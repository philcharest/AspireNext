using AspireNext.Server.Data;
using AspireNext.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspireNext.Server.Controllers;

public record AuditRunDto(int Id, DateTime StartedUtc, DateTime? CompletedUtc, AuditRunStatus Status, int ImagesChecked, int ImagesFlagged, int ProviderCalls, decimal ThresholdPercent, string? Error);
public record AuditMatchDto(string Provider, decimal MatchPercent, string? ImageUrl, string? SourcePageUrl, string? Title, string? Domain);
public record AuditResultDto(int Id, int AuditRunId, int ImageAssetId, string SourceKey, int? ProductId, AuditResultStatus Status, decimal HighestMatchPercent, string Providers, string? Error, DateTime CheckedUtc, List<AuditMatchDto> Matches);
public record ClearProductRequest(string Reason);

// Read access to the originality audit trail (written by AspireNext.Auditor) plus the manual override
// for false positives.
[ApiController]
[Route("api/admin/audits")]
[Authorize(Roles = "Admin")]
public class AdminAuditsController(AppDbContext db, ILogger<AdminAuditsController> logger) : ControllerBase
{
    [HttpGet("runs")]
    public async Task<IActionResult> GetRuns([FromQuery] int take = 50) =>
        Ok(await db.AuditRuns.OrderByDescending(r => r.StartedUtc).Take(Math.Clamp(take, 1, 200))
            .Select(r => new AuditRunDto(r.Id, r.StartedUtc, r.CompletedUtc, r.Status, r.ImagesChecked, r.ImagesFlagged, r.ProviderCalls, r.ThresholdPercent, r.Error))
            .ToListAsync());

    [HttpGet("runs/{id:int}")]
    public async Task<IActionResult> GetRun(int id)
    {
        var run = await db.AuditRuns.FindAsync(id);
        if (run is null) return NotFound();
        var results = await ResultsQuery().Where(r => r.AuditRunId == id).OrderByDescending(r => r.HighestMatchPercent).ToListAsync();
        return Ok(new { run = ToDto(run), results = results.Select(ToDto) });
    }

    [HttpGet("flagged")]
    public async Task<IActionResult> GetFlaggedProducts() =>
        Ok(await db.Products.Where(p => p.OriginalityStatus == OriginalityStatus.Flagged)
            .OrderByDescending(p => p.HighestMatchPercent)
            .Select(p => new { p.Id, p.Name, p.ImageUrl, p.HighestMatchPercent, p.FlaggedUtc })
            .ToListAsync());

    [HttpGet("products/{productId:int}")]
    public async Task<IActionResult> GetProductHistory(int productId)
    {
        var product = await db.Products.FindAsync(productId);
        if (product is null) return NotFound();
        var results = await ResultsQuery().Where(r => r.ImageAsset!.ProductId == productId)
            .OrderByDescending(r => r.CheckedUtc).Take(50).ToListAsync();
        return Ok(new
        {
            product.Id,
            product.Name,
            product.OriginalityStatus,
            product.LastVerifiedUtc,
            product.FlaggedUtc,
            product.HighestMatchPercent,
            history = results.Select(ToDto),
        });
    }

    // Marks a flagged product as reviewed-and-fine (false positive). Stays cleared until its image changes.
    [HttpPost("products/{productId:int}/clear")]
    [TypeFilter(typeof(AntiforgeryActionFilter))]
    public async Task<IActionResult> ClearProduct(int productId, ClearProductRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["Reason"] = ["A reason is required."] }));

        var product = await db.Products.FindAsync(productId);
        if (product is null) return NotFound();

        product.OriginalityStatus = OriginalityStatus.Cleared;
        product.FlaggedUtc = null;
        product.LastVerifiedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        logger.LogWarning("Product {ProductId} originality flag cleared by {User}: {Reason}", productId, User.Identity?.Name, request.Reason.Trim());
        return NoContent();
    }

    private IQueryable<AuditResult> ResultsQuery() =>
        db.AuditResults.Include(r => r.ImageAsset).Include(r => r.Matches);

    private static AuditRunDto ToDto(AuditRun r) =>
        new(r.Id, r.StartedUtc, r.CompletedUtc, r.Status, r.ImagesChecked, r.ImagesFlagged, r.ProviderCalls, r.ThresholdPercent, r.Error);

    private static AuditResultDto ToDto(AuditResult r) =>
        new(r.Id, r.AuditRunId, r.ImageAssetId, r.ImageAsset!.SourceKey, r.ImageAsset.ProductId, r.Status, r.HighestMatchPercent, r.Providers, r.Error, r.CheckedUtc,
            r.Matches.OrderByDescending(m => m.MatchPercent).Select(m => new AuditMatchDto(m.Provider, m.MatchPercent, m.ImageUrl, m.SourcePageUrl, m.Title, m.Domain)).ToList());
}
