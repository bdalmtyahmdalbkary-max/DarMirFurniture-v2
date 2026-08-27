using DarMirFurniture.Data;
using DarMirFurniture.Models;
using DarMirFurniture.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace DarMirFurniture.Services;

/// <summary>
/// Implements the tag CRUD and the maintenance of the ProductTags junction
/// table that realises the Many-to-Many relationship between products and tags.
/// </summary>
public class TagService : ITagService
{
    private readonly ApplicationDbContext _context;

    public TagService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Tag>> GetAllAsync()
    {
        return await _context.Tags
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<List<TagListItemViewModel>> GetAllWithUsageAsync()
    {
        // Column-level filtering: only the rendered columns are read, and the
        // usage counter is translated into a SQL sub-select on ProductTags.
        return await _context.Tags
            .OrderBy(t => t.Name)
            .Select(t => new TagListItemViewModel
            {
                Id = t.Id,
                Name = t.Name,
                Description = t.Description,
                IsActive = t.IsActive,
                CreatedAt = t.CreatedAt,
                ProductCount = t.ProductTags.Count
            })
            .ToListAsync();
    }

    public async Task<List<Tag>> GetActiveAsync()
    {
        return await _context.Tags
            .Where(t => t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync();
    }

    public async Task<Tag?> GetByIdAsync(int id)
    {
        return await _context.Tags.FirstOrDefaultAsync(t => t.Id == id);
    }

    /// <inheritdoc />
    public async Task<List<int>> GetTagIdsForProductAsync(int productId)
    {
        return await _context.ProductTags
            .Where(pt => pt.ProductId == productId)
            .Select(pt => pt.TagId)
            .ToListAsync();
    }

    /// <inheritdoc />
    public async Task<OperationResult> CreateAsync(Tag tag)
    {
        var name = (tag.Name ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(name))
        {
            return OperationResult.Fail("اسم الوسم مطلوب.");
        }

        if (await NameExistsAsync(name, null))
        {
            return OperationResult.Fail("يوجد وسم بنفس الاسم بالفعل.");
        }

        var entity = new Tag
        {
            Name = name,
            Description = tag.Description,
            IsActive = tag.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.Tags.Add(entity);
        await _context.SaveChangesAsync();

        return OperationResult.Ok("تم إنشاء الوسم بنجاح.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> UpdateAsync(Tag tag)
    {
        var existing = await _context.Tags.FirstOrDefaultAsync(t => t.Id == tag.Id);
        if (existing == null)
        {
            return OperationResult.Fail("الوسم غير موجود.");
        }

        var name = (tag.Name ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(name))
        {
            return OperationResult.Fail("اسم الوسم مطلوب.");
        }

        if (await NameExistsAsync(name, existing.Id))
        {
            return OperationResult.Fail("يوجد وسم بنفس الاسم بالفعل.");
        }

        // Only the editable fields are copied; CreatedAt keeps its stored value.
        existing.Name = name;
        existing.Description = tag.Description;
        existing.IsActive = tag.IsActive;

        await _context.SaveChangesAsync();
        return OperationResult.Ok("تم تحديث الوسم بنجاح.");
    }

    /// <inheritdoc />
    public async Task<OperationResult> DeleteAsync(int id)
    {
        var tag = await _context.Tags.FirstOrDefaultAsync(t => t.Id == id);
        if (tag == null)
        {
            return OperationResult.Fail("الوسم غير موجود.");
        }

        // The ProductTags rows cascade with the tag, the products themselves
        // are never touched.
        _context.Tags.Remove(tag);
        await _context.SaveChangesAsync();

        return OperationResult.Ok("تم حذف الوسم بنجاح مع إزالة ارتباطاته بالمنتجات.");
    }

    /// <inheritdoc />
    public async Task SetProductTagsAsync(int productId, IEnumerable<int>? tagIds)
    {
        var requested = (tagIds ?? Enumerable.Empty<int>())
            .Where(id => id > 0)
            .Distinct()
            .ToList();

        // Only ids that really exist are kept, so a manipulated form cannot
        // violate the ProductTags foreign key.
        var validTagIds = requested.Count == 0
            ? new List<int>()
            : await _context.Tags
                .Where(t => requested.Contains(t.Id))
                .Select(t => t.Id)
                .ToListAsync();

        var current = await _context.ProductTags
            .Where(pt => pt.ProductId == productId)
            .ToListAsync();

        var removed = current.Where(pt => !validTagIds.Contains(pt.TagId)).ToList();
        if (removed.Count > 0)
        {
            _context.ProductTags.RemoveRange(removed);
        }

        var currentIds = current.Select(pt => pt.TagId).ToHashSet();
        foreach (var tagId in validTagIds.Where(id => !currentIds.Contains(id)))
        {
            _context.ProductTags.Add(new ProductTag
            {
                ProductId = productId,
                TagId = tagId,
                AssignedAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Case-insensitive duplicate check that honours the unique index on
    /// Tags.Name, optionally excluding the record being edited.
    /// </summary>
    private async Task<bool> NameExistsAsync(string name, int? excludeId)
    {
        var lowered = name.ToLower();
        return await _context.Tags
            .AnyAsync(t => t.Name.ToLower() == lowered && (!excludeId.HasValue || t.Id != excludeId.Value));
    }
}