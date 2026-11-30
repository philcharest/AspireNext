using AspireNext.Server.Data;
using AspireNext.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspireNext.Server.Controllers;

// Product editing for the admin Products page. The descriptive fields and wrap style are editable -
// the image and orientation stay fixed because they're tied to the product's print files and Gelato
// productUid.
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminCatalogController(AppDbContext db) : ControllerBase
{
    private const int MaxTagLength = 40;

    [HttpGet("products")]
    public async Task<IActionResult> GetProducts()
    {
        var products = await db.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Category!.Name).ThenBy(p => p.Name)
            .ToListAsync();
        return Ok(products.Select(ToDto));
    }

    [HttpGet("products/{id:int}")]
    public async Task<IActionResult> GetProduct(int id)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        return product is null ? NotFound() : Ok(ToDto(product));
    }

    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories() =>
        Ok(await db.Categories.OrderBy(c => c.Name).Select(c => new AdminCategoryDto(c.Id, c.Name)).ToListAsync());

    [HttpPut("products/{id:int}")]
    [TypeFilter(typeof(AntiforgeryActionFilter))]
    public async Task<IActionResult> UpdateProduct(int id, UpdateProductRequest request)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        if (product is null)
            return NotFound();

        var name = request.Name.Trim();
        if (name.Length == 0)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["Name"] = ["Name is required."] }));

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["CategoryId"] = ["Unknown collection."] }));

        var tags = NormalizeTags(request.Tags);
        if (tags.Any(t => t.Length > MaxTagLength))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["Tags"] = [$"Tags can be at most {MaxTagLength} characters."] }));

        product.Name = name;
        product.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        product.Category = await db.Categories.FindAsync(request.CategoryId);
        product.WrapStyle = request.WrapStyle;
        product.Tags = tags;
        await db.SaveChangesAsync();

        return Ok(ToDto(product));
    }

    // Trimmed, lowercased, de-duplicated, empties dropped - so "Ocean", " ocean " and "OCEAN" are one tag.
    private static List<string> NormalizeTags(List<string>? tags) =>
        [.. (tags ?? [])
            .Select(t => t.Trim().ToLowerInvariant())
            .Where(t => t.Length > 0)
            .Distinct()];

    private static AdminProductDto ToDto(Product p) =>
        new(p.Id, p.Name, p.Description, p.ImageUrl, p.CategoryId, p.Category?.Name, p.Orientation, p.WrapStyle, p.Tags, p.OriginalityStatus, p.LastVerifiedUtc, p.HighestMatchPercent);
}
