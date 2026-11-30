using System.ComponentModel.DataAnnotations;

namespace AspireNext.Server.Models;

public record AdminProductDto(int Id, string Name, string? Description, string? ImageUrl, int CategoryId, string? CategoryName, CanvasOrientation Orientation, WrapStyle WrapStyle, List<string> Tags, OriginalityStatus OriginalityStatus, DateTime? LastVerifiedUtc, decimal? HighestMatchPercent);

public record AdminCategoryDto(int Id, string Name);

public record UpdateProductRequest(
    [property: Required, MaxLength(200)] string Name,
    [property: MaxLength(2000)] string? Description,
    int CategoryId,
    [property: EnumDataType(typeof(WrapStyle))] WrapStyle WrapStyle,
    [property: MaxLength(30)] List<string>? Tags);
