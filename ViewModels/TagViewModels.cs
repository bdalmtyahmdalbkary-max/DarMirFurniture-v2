using System.ComponentModel.DataAnnotations;

namespace DarMirFurniture.ViewModels;

/// <summary>
/// Column-level projection (DTO) used by the administration tag list. Only the
/// columns the table actually renders are selected from the database, plus the
/// number of products the tag is attached to, which is calculated from the
/// ProductTags junction table.
/// </summary>
public class TagListItemViewModel
{
    public int Id { get; set; }

    [Display(Name = "Tag Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Description")]
    public string? Description { get; set; }

    [Display(Name = "Is Active")]
    public bool IsActive { get; set; }

    [Display(Name = "Products")]
    public int ProductCount { get; set; }

    public DateTime CreatedAt { get; set; }
}