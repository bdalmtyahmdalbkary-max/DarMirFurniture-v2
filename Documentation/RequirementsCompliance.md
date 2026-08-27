# Requirements Compliance Matrix

Status legend
- **Implemented** — present in the code and verified by reading the referenced file
- **Implemented (runtime not verified here)** — code complete; the behaviour could
  not be executed in the audit environment because no .NET SDK is installed

---

## 1. Project Setup

| Requirement | Status | Evidence |
|-------------|--------|----------|
| ASP.NET Core MVC project (.NET 9) | Implemented | `DarMirFurniture.csproj`, `Program.cs` |
| MVC folder structure (Models / Views / Controllers) | Implemented | `Models/`, `Views/`, `Controllers/` |
| Areas used to separate administration | Implemented | `Areas/Admin/`, area route in `Program.cs` |
| Static assets served from `wwwroot` | Implemented | `wwwroot/css`, `wwwroot/js`, `wwwroot/images` |
| Configuration through `appsettings.json` | Implemented | connection string `DefaultConnection` |
| Dependency injection for all services | Implemented | `AddScoped` registrations in `Program.cs` |

## 2. Entity Framework Core — Code First

| Requirement | Status | Evidence |
|-------------|--------|----------|
| `DbContext` with `DbSet` per entity | Implemented | `Data/ApplicationDbContext.cs` (11 business `DbSet`s) |
| Code First migrations | Implemented | `Migrations/` incl. `ApplicationDbContextModelSnapshot.cs` |
| Migrations applied automatically | Implemented | `context.Database.Migrate()` in `Program.cs` |
| Fluent API configuration | Implemented | `OnModelCreating` — relationships, delete behaviour, indexes |
| Data annotations on entities | Implemented | `[Key]`, `[Required]`, `[StringLength]`, `[Range]`, `[Display]` in `Models/` |
| Seed data | Implemented | `Services/SeedData.cs` (idempotent) |

## 3. Relationships

| Requirement | Status | Evidence |
|-------------|--------|----------|
| One-to-One | Implemented | `ApplicationUser` ↔ `Cart` with `HasForeignKey<Cart>` |
| One-to-Many (multiple) | Implemented | `Category`→`Product`, `Brand`→`Product`, `Product`→`ProductImage`, `Product`→`Review`, `Order`→`OrderItem`, `Cart`→`CartItem`, `User`→`Order` |
| Many-to-Many | Implemented | `Product` ↔ `Tag` via `ProductTag`, composite key `{ProductId, TagId}` |
| Junction entity with payload | Implemented | `ProductTag.AssignedAt` |
| Delete behaviour chosen per relationship | Implemented | `SetNull` for category/brand, `Cascade` for owned children, `Restrict` for order history |
| Unique constraints | Implemented | `IX_Orders_OrderNumber`, `IX_Reviews_ProductId_UserId`, `IX_Tags_Name` |

## 4. CRUD Operations

| Entity | Create | Read | Update | Delete | Location |
|--------|--------|------|--------|--------|----------|
| Product | ✔ | ✔ | ✔ | ✔ (blocked when used in orders) | `Areas/Admin/Controllers/ProductsController.cs` |
| Category | ✔ | ✔ | ✔ | ✔ | `Areas/Admin/Controllers/CategoriesController.cs` |
| Brand | ✔ | ✔ | ✔ | ✔ | `Areas/Admin/Controllers/BrandsController.cs` |
| Tag | ✔ | ✔ | ✔ | ✔ | `Areas/Admin/Controllers/TagsController.cs` |
| Product ↔ Tag assignment | ✔ | ✔ | ✔ | ✔ | `TagService.SetProductTagsAsync`, tag checkboxes in product Create/Edit |
| Order | ✔ (checkout) | ✔ | ✔ (status) | ✔ soft delete (cancel) | `Controllers/OrdersController.cs`, `Areas/Admin/Controllers/OrdersController.cs` |
| Cart item | ✔ | ✔ | ✔ | ✔ | `Controllers/CartController.cs` |
| Review | ✔ | ✔ | ✔ | ✔ | `Controllers/ProductsController.cs`, `Areas/Admin/Controllers/ReviewsController.cs` |

Order deletion is intentionally a **soft delete**: cancelling preserves
`OrderItems` (the source of the reports) and restores the reserved stock. Rationale
in `Documentation/TechnicalExplanation.md`, §8.

## 5. Authentication and Authorisation

| Requirement | Status | Evidence |
|-------------|--------|----------|
| ASP.NET Core Identity | Implemented | `AddIdentity<ApplicationUser, IdentityRole>` in `Program.cs` |
| Extended user entity | Implemented | `Models/ApplicationUser.cs` (profile fields, `CreatedAt`) |
| Registration / login / logout | Implemented | `Controllers/AccountController.cs`, `Views/Account/` |
| Roles (`Admin`, `Customer`) | Implemented | seeded in `Services/SeedData.cs` |
| Role-based protection of admin area | Implemented | class-level `[Authorize(Roles = "Admin")]` on every admin controller |
| Authenticated-only customer actions | Implemented | `[Authorize]` on cart, checkout, orders, reviews |
| Access-denied handling | Implemented | `options.AccessDeniedPath = "/Account/AccessDenied"` |
| Ownership (object-level) checks | Implemented | `GetOrderDetailAsync(id, userId)`, `CancelOrderAsync(id, userId)`, review delete |
| Password policy and unique e-mail | Implemented | Identity options in `Program.cs` |
| CSRF protection | Implemented | `[ValidateAntiForgeryToken]` + `@Html.AntiForgeryToken()` on all POST forms |

## 6. Validation

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Data annotation validation | Implemented | `Models/`, `ViewModels/` |
| Client-side validation | Implemented | `_ValidationScriptsPartial` included on form views |
| Server-side `ModelState` checks | Implemented | every POST action re-checks and re-renders |
| Validation summary and per-field messages | Implemented | `asp-validation-summary`, `asp-validation-for` |
| Business rule validation | Implemented | `OperationResult` in tag/product/review/order services |
| Upload validation surfaced per file | Implemented | `ValidateUploadedImages` in admin `ProductsController` |
| Defensive input handling | Implemented | page/pageSize clamped; unknown tag ids filtered out |

## 7. Views and UI

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Razor views with layout | Implemented | `Views/Shared/_Layout.cshtml`, `Areas/Admin/Views/Shared/_AdminLayout.cshtml` |
| Partial views for reuse | Implemented | `_Navbar`, `_Footer`, `_ProductCard`, `_ValidationScriptsPartial` |
| Strongly typed views | Implemented | every view declares `@model` |
| Tag helpers for forms and links | Implemented | `asp-for`, `asp-action`, `asp-route-*`, `asp-validation-for` |
| Responsive design | Implemented | Bootstrap 5 grid across storefront and admin |
| User feedback messages | Implemented | `TempData["Success"]` / `TempData["Error"]` rendered in both layouts |
| Status shown with meaning | Implemented | colour-coded order status badges in customer and admin detail views |

## 8. Advanced Query Features

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Row-level filtering (`Where`) | Implemented | search term, category, brand, price range, availability, featured, new |
| Filtering across many-to-many | Implemented | `p.ProductTags.Any(pt => pt.TagId == filter.TagId)` |
| Column-level filtering (projection) | Implemented | `Select()` into `ProductListItemViewModel`, `TagListItemViewModel` |
| Eager loading `Include` | Implemented | `GetProductDetailAsync`, `GetAllOrdersAsync` |
| Multi-level eager loading `ThenInclude` | Implemented | `Reviews → User`, `ProductTags → Tag` |
| Sorting | Implemented | price asc/desc, name, newest, rating |
| Paging | Implemented | `Skip`/`Take` with `TotalPages`, filter-preserving page links |
| N+1 avoided | Implemented | tag names projected in the same statement as the product list |
| Aggregation for reports | Implemented | `Services/ReportService.cs` (`GroupBy`, `Sum`, `Average`, `Count`) |

## 9. File Upload

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Image upload | Implemented | `Services/ImageService.cs`, `IFormFile` on `ProductViewModel` |
| Multiple images per product | Implemented | `List<IFormFile>? Images`, `ProductImage` with `IsPrimary`, `DisplayOrder` |
| Type and size validation | Implemented | extension + content-type allow-list, 5 MB limit |
| Safe stored file name | Implemented | `Guid.NewGuid()` + validated extension |
| Update / delete images | Implemented | primary switch and delete in admin `ProductsController`; physical file removed |

## 10. Reporting

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Admin dashboard with KPIs | Implemented | `ReportService.GetDashboardAsync`, `Areas/Admin/Views/Dashboard/Index.cshtml` |
| Sales report with date range | Implemented | `GetSalesReportAsync` (inclusive end date) |
| Product / inventory report | Implemented | `GetProductReportAsync` (best sellers, category sales, low stock) |
| Customer report | Implemented | `GetCustomerReportAsync` (top and recent customers) |
| Cancelled orders excluded from turnover | Implemented | `o.Status != OrderStatus.Cancelled` in every money aggregate |

## 11. Documentation

| Requirement | Status | Evidence |
|-------------|--------|----------|
| Project overview | Implemented | `Documentation/ProjectOverview.md` |
| User guide | Implemented | `Documentation/UserGuide.md` |
| Class diagram | Implemented | `Documentation/ClassDiagram.md`, `Documentation/ClassDiagram.drawio` |
| Technical explanation of decisions | Implemented | `Documentation/TechnicalExplanation.md` |
| Technical discussion Q&A | Implemented | `Documentation/TechnicalDiscussionQuestions.md` |
| Compliance matrix | Implemented | this file |
| Repository / setup instructions | Implemented | `Documentation/GitHubSetup.md` |
| Code comments explaining *why* | Implemented | XML doc comments on service interfaces and non-obvious logic |

---

## 12. Runtime Verification — Open Item

The audit environment has no .NET SDK (`dotnet: command not found`), so the
following could **not** be executed here and remain to be confirmed on a machine
with the SDK and SQL Server LocalDB:

```
dotnet restore
dotnet build
dotnet run
```

Suggested walkthrough after `dotnet run` (migrations and seeding are automatic):

1. Register a new account, sign out, sign in again.
2. Sign in with the seeded `Admin` account and open `/Admin`.
3. Sign in with the seeded `Customer` account and open `/Admin` — expect the
   access-denied page.
4. Admin → Tags: create, edit, delete a tag; confirm the product counter.
5. Admin → Products: create a product with two images and two tags; edit it and
   change the tag selection; confirm the tags persist.
6. Storefront → Products: filter by tag, category, brand and price; sort; page.
7. Add to cart, checkout, then cancel the order from the customer order page and
   confirm the stock returns to its previous value.
8. Try to cancel a shipped order — expect a refusal message.
9. Open another customer's order id directly — expect `404`.
10. Admin → Reports: confirm the cancelled order is excluded from turnover.

Every other row in this matrix was verified by reading the code.