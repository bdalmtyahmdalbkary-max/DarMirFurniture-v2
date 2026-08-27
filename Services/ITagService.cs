using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;

namespace DarMirFurniture.Services;

/// <summary>
/// Business operations for the reusable product tags and for the
/// Product &lt;-&gt; Tag Many-to-Many association stored in ProductTags.
/// </summary>
public interface ITagService
{
    /// <summary>All tags, ordered by name (administration list).</summary>
    Task<List<Tag>> GetAllAsync();

    /// <summary>
    /// All tags projected into <see cref="TagListItemViewModel"/> including how
    /// many products use each tag.
    /// </summary>
    Task<List<TagListItemViewModel>> GetAllWithUsageAsync();

    /// <summary>Only the active tags, used for storefront filtering and forms.</summary>
    Task<List<Tag>> GetActiveAsync();

    Task<Tag?> GetByIdAsync(int id);

    /// <summary>Ids of the tags currently attached to a product.</summary>
    Task<List<int>> GetTagIdsForProductAsync(int productId);

    /// <summary>
    /// Creates a tag. Fails when the name is already used, because tag names
    /// are unique (IX_Tags_Name).
    /// </summary>
    Task<OperationResult> CreateAsync(Tag tag);

    /// <summary>
    /// Updates the editable fields of an existing tag. Only the allowed fields
    /// are copied from the posted model, which prevents over-posting.
    /// </summary>
    Task<OperationResult> UpdateAsync(Tag tag);

    /// <summary>
    /// Deletes a tag. The ProductTags rows are removed by the cascade delete
    /// configured in <c>ApplicationDbContext</c>, so products are never deleted.
    /// </summary>
    Task<OperationResult> DeleteAsync(int id);

    /// <summary>
    /// Replaces the tag assignments of a product with the supplied set: missing
    /// pairs are inserted and removed pairs are deleted. Unknown tag ids are
    /// ignored so a manipulated form cannot break the foreign key.
    /// </summary>
    Task SetProductTagsAsync(int productId, IEnumerable<int>? tagIds);
}