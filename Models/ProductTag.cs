using System.ComponentModel.DataAnnotations.Schema;

namespace DarMirFurniture.Models;

/// <summary>
/// Junction (join) entity that implements the Many-to-Many relationship
/// between <see cref="Product"/> and <see cref="Tag"/>. The composite primary
/// key (ProductId, TagId) is configured with the Fluent API in
/// <c>ApplicationDbContext.OnModelCreating</c> and guarantees that the same tag
/// cannot be attached twice to the same product.
/// </summary>
public class ProductTag
{
    public int ProductId { get; set; }

    public int TagId { get; set; }

    /// <summary>Extra payload that justifies the explicit junction entity.</summary>
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties
    [ForeignKey(nameof(ProductId))]
    public Product Product { get; set; } = null!;

    [ForeignKey(nameof(TagId))]
    public Tag Tag { get; set; } = null!;
}