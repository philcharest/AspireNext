namespace AspireNext.Server.Models;

public enum OriginalityStatus
{
    Unverified,
    Verified,
    Flagged,
    // A human reviewed a flagged match and cleared it; stays verified until a new audit finds a different match.
    Cleared,
}

public enum AuditRunStatus { Running, Completed, Failed }

public enum AuditResultStatus { Clear, Flagged, Error }

public class ImageAsset
{
    public int Id { get; set; }

    // Stable identity of the source, e.g. "folder:abstract/foo.png" or "product:12".
    public required string SourceKey { get; set; }
    public required string FilePath { get; set; }
    public required string Sha256 { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int? ProductId { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastAuditedUtc { get; set; }
}

public class AuditRun
{
    public int Id { get; set; }
    public DateTime StartedUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedUtc { get; set; }
    public AuditRunStatus Status { get; set; } = AuditRunStatus.Running;
    public int ImagesChecked { get; set; }
    public int ImagesFlagged { get; set; }
    public int ProviderCalls { get; set; }
    public decimal ThresholdPercent { get; set; }
    public string? Error { get; set; }
    public List<AuditResult> Results { get; set; } = [];
}

public class AuditResult
{
    public int Id { get; set; }
    public int AuditRunId { get; set; }
    public int ImageAssetId { get; set; }
    public ImageAsset? ImageAsset { get; set; }
    public AuditResultStatus Status { get; set; }
    public decimal HighestMatchPercent { get; set; }
    public string Providers { get; set; } = "";
    public string? Error { get; set; }
    public DateTime CheckedUtc { get; set; } = DateTime.UtcNow;
    public List<AuditMatch> Matches { get; set; } = [];
}

public class AuditMatch
{
    public int Id { get; set; }
    public int AuditResultId { get; set; }
    public required string Provider { get; set; }
    public decimal MatchPercent { get; set; }
    public string? ImageUrl { get; set; }
    public string? SourcePageUrl { get; set; }
    public string? Title { get; set; }
    public string? Domain { get; set; }
}
