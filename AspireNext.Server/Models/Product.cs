namespace AspireNext.Server.Models;

public class Product
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    // Decides which way round each CanvasSize is printed and which Gelato productUid ("ver"/"hor")
    // orders use. Pricing lives on CanvasSize - every product is sold in all sizes.
    public CanvasOrientation Orientation { get; set; } = CanvasOrientation.Portrait;

    // Image wrap suits art that continues naturally past its edges (landscapes, patterns); mirror
    // wrap keeps a subject near the edge on the front. Set per product from the admin Products page.
    public WrapStyle WrapStyle { get; set; } = WrapStyle.ImageWrap;

    // Free-form labels (e.g. "ocean", "blue", "bedroom") edited from the admin Products page.
    // Stored lowercase and de-duplicated - see AdminCatalogController.NormalizeTags.
    public List<string> Tags { get; set; } = [];

    // Set by the image originality audit (AspireNext.Auditor). Flagged products are hidden from the
    // storefront and can't be added to a cart.
    public OriginalityStatus OriginalityStatus { get; set; } = OriginalityStatus.Unverified;
    public DateTime? LastVerifiedUtc { get; set; }
    public DateTime? FlaggedUtc { get; set; }
    public decimal? HighestMatchPercent { get; set; }
}
