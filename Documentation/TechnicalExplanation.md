# DarMirFurniture — Technical Explanation

This document explains **how** the solution is built and **why** each technical
decision was taken. It is written so that every claim can be verified by opening
the referenced file.

---

## 1. Solution Shape

A single ASP.NET Core 9 MVC web project hosts two surfaces:

| Surface | Route | Protection |
|---------|-------|------------|
| Storefront | `/`, `/Products`, `/Cart`, `/Orders` | Public, cart/checkout requires sign-in |
| Administration | `/Admin/...` | `[Area("Admin")]` + `[Authorize(Roles = "Admin")]` |

The request pipeline is strictly layered:

```
Browser → Controller → I*Service → ApplicationDbContext → SQL Server
                ↓
            ViewModel → Razor View → HTML
```

**Why this layering?** Controllers contain no LINQ and no `DbContext`. Every rule
(“a product that appears in an order cannot be deleted”, “a customer may review a
product only once”, “a shipped order cannot be cancelled”) lives in one service
method, so the rule cannot be bypassed by adding a second controller later.

Services are registered in `Program.cs` and resolved by constructor injection:

```csharp
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<IOrderService, OrderService>();
// ... category, brand, cart, review, report, image
```

`AddScoped` is used because a service must share the same `DbContext` instance
for the whole request; a singleton would leak a `DbContext` across requests and a
transient would break change tracking inside one action.

---

## 2. Database Design (EF Core Code First)

`Data/ApplicationDbContext.cs` derives from `IdentityDbContext<ApplicationUser>`,
so the Identity tables and the business tables live in the same database and can
participate in the same transaction.

### 2.1 One-to-One — `ApplicationUser` ↔ `Cart`

```csharp
modelBuilder.Entity<Cart>()
    .HasOne(c => c.User)
    .WithOne(u => u.Cart)
    .HasForeignKey<Cart>(c => c.UserId)
    .OnDelete(DeleteBehavior.Cascade);
```

`HasForeignKey<Cart>` is mandatory in a one-to-one relationship: EF Core cannot
guess which of the two ends owns the foreign key. Cascade is correct here because
a cart has no meaning without its owner.

### 2.2 One-to-Many

| Parent | Child | Delete behaviour | Reason |
|--------|-------|------------------|--------|
| `Category` | `Product` | `SetNull` | Deleting a category must not delete the products; they simply become uncategorised |
| `Brand` | `Product` | `SetNull` | Same reasoning |
| `Product` | `ProductImage` | `Cascade` | An image cannot exist without its product |
| `Product` | `Review` | `Cascade` | A review of a removed product is meaningless |
| `Order` | `OrderItem` | `Cascade` | Lines belong to the order document |
| `Cart` | `CartItem` | `Cascade` | Lines belong to the cart |
| `ApplicationUser` | `Order` | `Restrict` | A customer with order history must not be silently deleted |
| `Product` | `OrderItem` | `Restrict` | Protects historical sales data |

### 2.3 Many-to-Many — `Product` ↔ `Tag` through `ProductTag`

An **explicit join entity** is used instead of the implicit skip navigation:

```csharp
modelBuilder.Entity<ProductTag>()
    .HasKey(pt => new { pt.ProductId, pt.TagId });
```

**Why explicit?**
1. The junction carries its own payload (`AssignedAt`), which an implicit
   many-to-many cannot store.
2. The composite primary key makes a duplicated `(ProductId, TagId)` pair
   impossible at the database level, not only in C#.
3. `DbSet<ProductTag>` can be queried and modified directly, which
   `TagService.SetProductTagsAsync` relies on.

Both foreign keys cascade, so deleting a product or a tag removes only the
association rows — never the entity on the other side.

### 2.4 Constraints enforced by the database

| Index | Purpose |
|-------|---------|
| `IX_Orders_OrderNumber` (unique) | Two concurrent checkouts cannot produce the same order number |
| `IX_Reviews_ProductId_UserId` (unique) | Guarantees “one review per customer per product” even under a double POST |
| `IX_Tags_Name` (unique) | Tag names stay unique; `TagService` reports it as a friendly message |

**Why enforce this in the database and in C#?** The C# check produces a readable
message; the unique index is the last line of defence against a race condition
where two requests pass the check simultaneously.

---

## 3. Query Strategy — `Include`, `ThenInclude`, `Select`

Two different techniques are used deliberately.

### 3.1 List pages use projection (`Select`) with **no** `Include`

`ProductService.GetFilteredProductsAsync`:

```csharp
var query = _context.Products.AsQueryable();   // no Include on purpose
...
.Select(p => new ProductListItemViewModel
{
    Id = p.Id,
    Name = p.Name,
    PrimaryImageUrl = ...,
    CategoryName = p.Category != null ? p.Category.Name : null,
    AverageRating = p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0,
    TagNames = p.ProductTags.OrderBy(pt => pt.Tag.Name)
                            .Select(pt => pt.Tag.Name).ToList()
})
```

**Why no `Include` here?** `Include` loads the *entire* related entity graph.
Because the result is immediately projected into a ViewModel, EF Core already
generates the joins it needs for the referenced columns. Adding `Include` would
transfer every column of every brand, category, image and review row and then
throw most of them away. Removing it reduces the payload without changing the
rendered page.

`TagNames` is projected in the *same* SQL statement, so a 12-product page still
issues one query — there is no N+1 problem.

### 3.2 Detail pages use `Include` + `ThenInclude`

`ProductService.GetProductDetailAsync`:

```csharp
var product = await _context.Products
    .Include(p => p.Brand)
    .Include(p => p.Category)
    .Include(p => p.ProductImages)
    .Include(p => p.Reviews).ThenInclude(r => r.User)
    .Include(p => p.ProductTags).ThenInclude(pt => pt.Tag)
    .FirstOrDefaultAsync(p => p.Id == id);
```

**Why `Include` here?** The page renders the whole aggregate: gallery, brand,
category, every review with its author name, and every tag. Eager loading pulls
it in one round trip.

**Why `ThenInclude`?** `Include(p => p.Reviews)` reaches only the reviews.
The review author lives one level deeper, so `ThenInclude(r => r.User)` is
required; without it, `r.User.FirstName` would be `null` (or trigger a lazy load
that is not enabled in this project). The same applies to
`ProductTags → Tag`: the junction row alone only contains ids.

### 3.3 Filtering, sorting and paging

Row-level filtering is composed with `Where()` before the page is taken, so the
`TotalCount` used for pagination reflects the filter:

```csharp
if (filter.CategoryId.HasValue)  query = query.Where(p => p.CategoryId == filter.CategoryId);
if (filter.MinPrice.HasValue)    query = query.Where(p => p.Price >= filter.MinPrice);
if (filter.TagId.HasValue)
    query = query.Where(p => p.ProductTags.Any(pt => pt.TagId == filter.TagId.Value));
```

The tag filter demonstrates filtering **across** the many-to-many relationship:
`Any()` becomes an SQL `EXISTS` sub-query over `ProductTags`.

Sorting uses a `switch` expression that returns an `IQueryable`, so ordering is
also executed by SQL Server, not in memory:

```csharp
query = filter.SortBy switch
{
    "price_asc"  => query.OrderBy(p => p.DiscountPrice ?? p.Price),
    "price_desc" => query.OrderByDescending(p => p.DiscountPrice ?? p.Price),
    "rating"     => query.OrderByDescending(p => p.Reviews.Any() ? p.Reviews.Average(r => r.Rating) : 0),
    ...
};
```

Paging is defensive — a hand-edited query string cannot break the page or ask for
an unbounded page size:

```csharp
if (filter.Page < 1) filter.Page = 1;
if (filter.PageSize < 1 || filter.PageSize > 60) filter.PageSize = 12;
```

### 3.4 Reporting: keeping aggregates translatable

`ReportService` aggregates from the side EF Core can translate. Instead of
grouping orders and then navigating inside the group, category sales are
aggregated *from the categories*:

```csharp
_context.Categories.Select(c => new CategorySalesViewModel
{
    CategoryName = c.Name,
    ProductCount = c.Products.Count,
    TotalSold = c.Products.SelectMany(p => p.OrderItems).Sum(oi => (int?)oi.Quantity) ?? 0
})
```

The cast to `(int?)`/`(decimal?)` before `Sum` is intentional: SQL `SUM` over an
empty set returns `NULL`, which cannot be assigned to a non-nullable `int`. The
`?? 0` supplies the business answer (“nothing sold yet”).

The customer report is deliberately split into two steps — group the orders in
SQL, then resolve the user rows for the resulting ids — because Identity's
`GetUsersInRoleAsync` is not an `IQueryable` and cannot be joined in the database.

---

## 4. Authentication and Authorisation

`ApplicationUser` extends `IdentityUser` with profile fields, so the profile is
stored once instead of in a parallel table.

`Program.cs` configures the password policy, unique e-mail and the cookie paths:

```csharp
options.LoginPath = "/Account/Login";
options.AccessDeniedPath = "/Account/AccessDenied";
```

**Why a custom `AccessDeniedPath`?** Without it, a signed-in `Customer` who opens
`/Admin` receives a bare 404/redirect loop. With it the user gets an explanatory
page — authorisation failures are a normal, handled outcome.

Two roles are seeded, `Admin` and `Customer`. Protection is declarative:

- Every admin controller carries `[Authorize(Roles = "Admin")]` at class level, so
  a new action is protected by default instead of by remembering an attribute.
- Customer-only actions (cart, checkout, orders, reviews) carry `[Authorize]`.

**Object-level authorisation is separate from role checks.** Being signed in is
not enough to open *someone else's* order, so the service takes the user id:

```csharp
public async Task<Order?> GetOrderDetailAsync(int orderId, string? userId = null)
// userId supplied  → “only if it belongs to this customer”
// userId null      → administrator, any order
```

The same pattern secures cancellation, review deletion and cart mutation. Without
it, changing the id in the URL would expose another customer's data (an IDOR
vulnerability).

Every state-changing action is `[HttpPost]` + `[ValidateAntiForgeryToken]` and
every form renders `@Html.AntiForgeryToken()`. **Why?** A `GET` that deletes data
can be triggered by an `<img>` tag or prefetched by a browser; the token stops a
third-party site from submitting the form on the user's behalf.

---

## 5. Validation

Validation exists at three levels and each level has a distinct job.

1. **Model annotations** — the single declaration of the rule:

   ```csharp
   [Required(ErrorMessage = "اسم الوسم مطلوب")]
   [StringLength(60)]
   public string Name { get; set; } = string.Empty;

   [Range(0.01, 1000000)]
   public decimal Price { get; set; }
   ```

2. **Client side** — `_ValidationScriptsPartial` gives instant feedback. It is a
   convenience only; it can be disabled in the browser.

3. **Server side** — authoritative. Every POST re-checks and re-renders the form
   with the submitted values so nothing is retyped:

   ```csharp
   if (!ModelState.IsValid)
   {
       await LoadDropdowns();          // dropdowns are not posted back
       return View(model);
   }
   ```

   `LoadDropdowns()` must be called again on the failure path; forgetting it is a
   classic bug that throws a `NullReferenceException` on the redisplayed page.

**Business validation is not an annotation.** Rules that need the database return
an `OperationResult` instead of throwing:

```csharp
public record OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message)   => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}
```

The controller turns it into a message the user can act on:

```csharp
var result = await _tagService.CreateAsync(tag);
if (!result.Success)
{
    ModelState.AddModelError(nameof(Tag.Name), result.Message);
    return View(tag);
}
```

**Why a result object rather than an exception?** “This tag name already exists”
is an expected outcome of normal use, not a fault. Exceptions would be more
expensive and would hide the message behind an error page.

---

## 6. ViewModels — Why Entities Are Not Bound Directly

Admin forms bind to `ProductViewModel`, not to `Product`.

**Over-posting protection.** If the form bound to `Product`, an attacker could add
`CreatedAt` or navigation ids to the POST body and the model binder would accept
them. `ProductViewModel` exposes only the editable fields, so the extra values
have nowhere to land. In `TagService.UpdateAsync` the same idea is applied when
copying fields:

```csharp
existing.Name = name;
existing.Description = tag.Description;
existing.IsActive = tag.IsActive;   // CreatedAt intentionally untouched
```

**File uploads.** `List<IFormFile>? Images` belongs on the ViewModel; an entity
must never carry an HTTP type.

**Projection.** `ProductListItemViewModel`, `ProductDetailViewModel` and
`TagListItemViewModel` are what makes the column-level `Select()` possible.
`TagListItemViewModel.ProductCount` maps to `t.ProductTags.Count`, i.e. a single
SQL sub-select per tag instead of loading every association row.

---

## 7. Tags — the Many-to-Many Feature End to End

| Layer | Element |
|-------|---------|
| Entity | `Models/Tag.cs`, `Models/ProductTag.cs` |
| Configuration | composite key + cascades + `IX_Tags_Name` |
| Service | `Services/ITagService.cs`, `Services/TagService.cs` |
| Admin CRUD | `Areas/Admin/Controllers/TagsController.cs`, `Areas/Admin/Views/Tags/*` |
| Assignment UI | tag checkboxes in `Areas/Admin/Views/Products/Create.cshtml` and `Edit.cshtml` |
| Storefront filter | `TagId` dropdown in `Views/Products/Index.cshtml` |
| Display | badges in `_ProductCard.cshtml` and `Views/Products/Details.cshtml` |

`SetProductTagsAsync` synchronises the junction table by **diffing** rather than
delete-all-then-insert:

```csharp
var validTagIds = await _context.Tags.Where(t => requested.Contains(t.Id))
                                     .Select(t => t.Id).ToListAsync();
var current  = await _context.ProductTags.Where(pt => pt.ProductId == productId).ToListAsync();
var removed  = current.Where(pt => !validTagIds.Contains(pt.TagId)).ToList();
// remove `removed`, insert the ids that are not in `current`
```

**Why filter against `_context.Tags` first?** The posted ids come from the browser
and can be edited. Keeping only ids that really exist means a tampered form
produces a no-op instead of a foreign-key violation.

**Why diff instead of clear-and-reinsert?** The original `AssignedAt` of a tag
that is kept is preserved, and the database performs fewer writes.

The Edit action pre-selects the current assignment through
`GetTagIdsForProductAsync`, so an admin who edits only the price does not
accidentally clear the tags.

---

## 8. Orders — Soft Delete Instead of Hard Delete

An order is never physically removed. `CancelOrderAsync` moves it to
`OrderStatus.Cancelled` and returns the reserved stock:

```csharp
if (!string.IsNullOrEmpty(userId) && order.UserId != userId)
    return OperationResult.Fail("لا تملك صلاحية إلغاء هذا الطلب.");

if (order.Status is OrderStatus.Shipped or OrderStatus.Delivered)
    return OperationResult.Fail("لا يمكن إلغاء طلب تم شحنه أو تسليمه...");

foreach (var item in order.OrderItems)
    product.StockQuantity += item.Quantity;

order.Status = OrderStatus.Cancelled;
```

**Why soft delete?**
1. `OrderItems` is the source of the sales and best-seller reports. Deleting an
   order would silently change history and make yesterday's report irreproducible.
2. `Order → ApplicationUser` and `OrderItem → Product` are configured as
   `Restrict`, so a hard delete would either fail or require destroying the very
   references the reports need.
3. Customers expect a cancelled order to remain visible in their history.

**Why restore stock?** Checkout decrements `StockQuantity` to reserve the goods.
If cancellation did not add it back, the inventory and low-stock report would
drift away from reality after every cancellation.

The reports exclude cancelled orders (`o.Status != OrderStatus.Cancelled`), so
turnover is not inflated by orders that were never fulfilled.

`UpdateOrderStatusAsync` delegates to the same routine when an admin selects
`Cancelled` in the dropdown, so there is exactly **one** implementation of
“cancel” and the stock can never be restored twice.

The action is reachable from both sides: `Views/Orders/Details.cshtml` (customer,
own order) and `Areas/Admin/Views/Orders/Details.cshtml` (administrator). The
button is hidden once the order is shipped, delivered or already cancelled, so
the UI never offers an operation the service will reject.

---

## 9. File Upload

`Services/ImageService.cs` owns all upload logic.

```csharp
var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
// allow-list of extensions + content types, max 5 MB
var fileName = $"{Guid.NewGuid()}{extension}";
```

**Why a GUID file name?** It prevents two customers' `sofa.jpg` from overwriting
each other and neutralises path traversal (`../../web.config`) contained in the
original file name.

**Why an allow-list?** A deny-list can always be circumvented by a new extension.

Validation errors are attached per file so the admin sees exactly which upload
failed instead of silently losing it:

```csharp
var error = _imageService.GetValidationError(file);
if (error != null) ModelState.AddModelError(nameof(model.Images), $"{file.FileName}: {error}");
```

Deleting a product image removes both the database row and the physical file, so
`wwwroot` does not accumulate orphans.

---

## 10. Migrations and Seeding

`Program.cs` applies migrations and seeds at startup:

```csharp
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    context.Database.Migrate();
    await SeedData.InitializeAsync(scope.ServiceProvider);
}
```

**Why `Migrate()` and not `EnsureCreated()`?** `EnsureCreated()` ignores the
migration history, so the schema could never be upgraded afterwards. `Migrate()`
applies exactly the pending migrations and records them.

**Why a scope?** `DbContext` is scoped; resolving it from the root provider would
create a container-lifetime instance that is never disposed.

`SeedData` is **idempotent** — it checks before it inserts, so restarting the app
does not duplicate roles, users, products or tags. The seed creates both roles,
one `Admin` and one `Customer` account, the catalogue with images and tags, a
sample order and sample reviews, which means a grader can exercise every screen
immediately after `dotnet run`.

---

## 11. Known Limitation

The environment used for this audit has no .NET SDK installed
(`dotnet: command not found`), therefore `dotnet restore`, `dotnet build` and
`dotnet run` could not be executed here and the runtime walkthrough could not be
recorded. The code was reviewed statically end to end. To verify locally:

```
dotnet restore
dotnet build
dotnet run
```

Migrations and seeding run automatically on first start.