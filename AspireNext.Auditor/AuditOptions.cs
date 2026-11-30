namespace AspireNext.Auditor;

public class AuditOptions
{
    // Folder of newly created images to audit (location to be provided).
    public string? Folder { get; set; }

    // Where the storefront's product images live on disk (frontend/public); product ImageUrl is relative to it.
    public string? ProductImagesRoot { get; set; }

    // Publicly reachable base URL that serves both audited folders and product images (SerpAPI must be
    // able to fetch the image). Folder images are mapped as PublicBaseUrl + "/audit/" + relative path.
    public string? PublicBaseUrl { get; set; }

    public double ThresholdPercent { get; set; } = 15;
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(6);

    // Verified images are re-checked after this long, since the web changes.
    public TimeSpan RecheckAfter { get; set; } = TimeSpan.FromDays(30);
    public int MaxImagesPerRun { get; set; } = 50;
    public int MaxCandidatesPerImage { get; set; } = 20;
    public bool AuditProducts { get; set; } = true;
    public bool RunOnStartup { get; set; } = true;
}

public class SerpApiOptions
{
    public string? ApiKey { get; set; }
}
