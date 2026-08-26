using System.ComponentModel.DataAnnotations;

namespace DarMirFurniture.Models;

/// <summary>
/// A reusable descriptive label (style, room, promotion...) that can be
/// attached to many products. Together with <see cref="ProductTag"/> it forms
/// an explicit Many-to-Many relationship with <see cref="Product"/>.
/// </summary>
public class Tag
{
    [Key]
    public int Id { get; set; }

    [Required(ErrorMessage = "اسم الوسم مطلوب")]
    [StringLength(60, ErrorMessage = "اسم الوسم يجب أن لا يتجاوز 60 حرفاً")]
    [Display(Name = "Tag Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Is Active")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation Properties - Many-to-Many through the junction entity
    public ICollection<ProductTag> ProductTags { get; set; } = new List<ProductTag>();
}