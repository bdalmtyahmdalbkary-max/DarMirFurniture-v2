# Technical Discussion — Questions and Answers

Prepared answers for the oral defence of the project. Every answer refers to code
that exists in this repository.

---

### 1. Why is there a service layer at all? The controller could call `DbContext` directly.

It could, but then each rule would live wherever it was first needed. “A product
that appears in an order cannot be deleted” is checked in
`ProductService.DeleteProductAsync`; the storefront, the admin area and any future
API all go through that one method. Controllers are reduced to translating HTTP
into a service call and choosing a view, which is also what makes them readable.

---

### 2. What is the difference between `Include` and `Select`, and why does the product list use `Select` while the detail page uses `Include`?

`Include` performs eager loading of complete related entities. `Select` performs a
projection: only the listed columns are read into a ViewModel.

The list page renders a name, price, one image URL, a category name, a rating and
tag labels. Projecting exactly those columns means SQL Server returns a narrow
result set. If `Include(p => p.Reviews)` were added, every review row of every
product on the page would travel over the wire only to be reduced to an average.

The detail page is the opposite case: it genuinely renders the whole aggregate —
gallery, brand, category, every review with its author, every tag — so eager
loading it in one round trip is cheaper than several projections.

---

### 3. Why is `ThenInclude` necessary?

`Include` navigates one level. `Include(p => p.Reviews)` loads the reviews but not
the author of each review, so `review.User.FirstName` would be unavailable.
`ThenInclude(r => r.User)` continues from the *included* entity to the next level.
The same applies to the junction table: `Include(p => p.ProductTags)` returns rows
that contain only `ProductId` and `TagId`, so `ThenInclude(pt => pt.Tag)` is
required to obtain `Tag.Name`.

---

### 4. How is the many-to-many relationship implemented, and why not let EF Core create the join table implicitly?

`ProductTag` is an explicit entity with the composite key
`{ ProductId, TagId }`. Three reasons:

1. It stores an extra column, `AssignedAt`, which an implicit join table cannot.
2. The composite primary key makes a duplicate pair impossible in the database.
3. `DbSet<ProductTag>` can be queried and written directly, which
   `TagService.SetProductTagsAsync` uses to diff the assignment.

---

### 5. How do you filter products by tag without loading everything into memory?

```csharp
query = query.Where(p => p.ProductTags.Any(pt => pt.TagId == filter.TagId.Value));
```

`Any()` inside a `Where()` on an `IQueryable` is translated into an SQL `EXISTS`
sub-query. Nothing is materialised until `ToListAsync()`, and the filter is
applied before `Skip`/`Take` so the pagination count is correct.

---

### 6. What happens when a tag is deleted while products are using it?

The `ProductTag → Tag` relationship is `Cascade`, so the database removes the
association rows. The products themselves are untouched — they simply lose that
label. That is why deleting a tag is allowed even when `ProductCount` is greater
than zero, while deleting a *product* that appears in an order is refused: the
association row is disposable, sales history is not.

---

### 7. Why is an order cancelled rather than deleted?

`OrderItems` is the data source of the sales report and the best-seller report.
Deleting an order would rewrite history and make an earlier report
irreproducible. In addition, `Order → ApplicationUser` and `OrderItem → Product`
are configured as `Restrict`, so a hard delete would fail unless the referenced
records were destroyed too. `CancelOrderAsync` therefore sets
`OrderStatus.Cancelled`, and every report filters
`o.Status != OrderStatus.Cancelled` so turnover is not inflated.

---

### 8. Why does cancelling an order change `StockQuantity`?

Checkout decrements the stock to reserve the goods. If cancellation did not add
the quantities back, the reserved units would be lost forever and the low-stock
report would eventually recommend reordering items that are actually on the shelf.

---

### 9. How do you prevent the stock from being restored twice?

There is a single implementation. `UpdateOrderStatusAsync` does not set the status
itself when the target is `Cancelled`; it calls `CancelOrderAsync`, which begins
by rejecting an order that is already cancelled. A double click therefore produces
a message, not a second stock increase.

---

### 10. A customer changes the id in `/Orders/Details/57`. What stops them from reading someone else's order?

The service filters by owner:

```csharp
var order = await _orderService.GetOrderDetailAsync(id, userId);
if (order == null) return NotFound();
```

With a `userId` the query only matches that customer's orders, so a foreign id
returns `null` and the controller answers `NotFound()` — it does not even confirm
that the order exists. `CancelOrderAsync` repeats the check before mutating.
`[Authorize]` alone would not be sufficient: it proves *who* the user is, not
*what* they own.

---

### 11. Why bind admin forms to `ProductViewModel` instead of `Product`?

Over-posting. The model binder fills any property it finds in the request body,
so a hand-crafted POST could set `CreatedAt` or a navigation id on an entity.
`ProductViewModel` contains only the editable fields, so those values have nowhere
to bind. It also lets the form carry `List<IFormFile> Images`, which has no place
on a database entity.

---

### 12. Client-side validation is already enabled. Why validate again on the server?

Client validation is a usability feature and can be removed with the browser
developer tools or bypassed entirely with a direct HTTP request. `ModelState` on
the server is the authoritative check. The server also enforces rules the client
cannot know, such as tag-name uniqueness, which requires a database lookup.

---

### 13. Why does `LoadDropdowns()` have to be called again when `ModelState` is invalid?

`ViewBag.Categories`, `ViewBag.Brands` and `ViewData["AvailableTags"]` are built
per request and are not part of the POST body. Returning `View(model)` without
rebuilding them renders a page whose `<select>` sources are `null`, which throws.

---

### 14. Why `OperationResult` instead of throwing an exception?

“This tag name already exists” and “this product is used in an order” are expected
outcomes of normal use, not faults. A result object lets the controller turn the
reason into a message on the exact field. Exceptions are more expensive, and using
them for control flow hides the reason behind a generic error page.

---

### 15. How is “one review per customer per product” enforced?

Twice, on purpose. `ReviewService` checks for an existing review and returns a
friendly `OperationResult`; the unique index
`IX_Reviews_ProductId_UserId` guarantees it in the database even if two requests
pass the check at the same instant. The UI also hides the form once
`ProductDetailViewModel.HasReviewed` is true, so the user is not invited to fail.

---

### 16. Why is the uploaded file renamed to a GUID?

Two reasons: collision (two customers uploading `sofa.jpg`) and security. The
original name is attacker-controlled and can contain traversal segments such as
`../../appsettings.json`. Generating the name server-side and keeping only the
validated extension removes both problems. Type and size are checked against an
allow-list, because a deny-list is always incomplete.

---

### 17. Why `AddScoped` for the services rather than singleton or transient?

`DbContext` is registered as scoped and is not thread-safe. A singleton service
would capture one `DbContext` for the application lifetime, accumulating tracked
entities and crossing requests. Transient would create several `DbContext`
instances inside one request, so changes tracked in one would be invisible to the
other. Scoped means one instance per request — exactly the unit of work.

---

### 18. Why `Migrate()` at startup instead of `EnsureCreated()`?

`EnsureCreated()` builds the schema from the current model and ignores the
migration history, so the database can never be upgraded afterwards.
`Migrate()` applies the pending migrations in order and records them in
`__EFMigrationsHistory`, which is what makes the project runnable on a clean
machine *and* upgradeable later.

---

### 19. Why must the seeding be idempotent?

It runs on every start. Without the existence checks, each `dotnet run` would add
another set of roles, users, products and tags, and the unique indexes on
`Tags.Name` and `Orders.OrderNumber` would begin to throw. `SeedData` checks
before inserting, so a restart is a no-op.

---

### 20. Why does the report code cast to `(int?)` / `(decimal?)` before `Sum()`?

SQL `SUM` over zero rows returns `NULL`, which cannot be materialised into a
non-nullable `int` or `decimal`. Casting makes the projection nullable and `?? 0`
supplies the business meaning: “nothing has been sold yet”.

---

### 21. Why is the customer report executed as two queries?

The order totals are grouped in SQL. The user details, however, come from Identity
via `GetUsersInRoleAsync`, which returns a materialised list rather than an
`IQueryable`, so it cannot be joined inside the database. Grouping first and then
resolving only the ten resulting ids keeps the aggregation in SQL and limits the
second query to a handful of rows.

---

### 22. Where does authorisation for the admin area come from, and could a new action forget it?

`[Authorize(Roles = "Admin")]` is applied at **class** level on every controller in
`Areas/Admin/Controllers`, so a newly added action inherits the requirement
instead of depending on the developer remembering an attribute. `Program.cs` also
sets `AccessDeniedPath`, so a signed-in customer who tries `/Admin` receives an
explanatory page rather than a redirect loop.

---

### 23. Why is every mutating action a POST with an anti-forgery token?

A `GET` that changes state can be triggered by an `<img src>` or by a browser
prefetching a link, which means data could be modified without the user acting.
`[ValidateAntiForgeryToken]` additionally proves that the POST originated from a
form this site rendered, blocking a third-party page from submitting on the
signed-in user's behalf.

---

### 24. What would you improve with more time?

Move checkout stock decrement and order creation into an explicit transaction with
concurrency tokens so two simultaneous checkouts cannot oversell the last unit;
replace the full-list pagination links with a windowed pager for large catalogues;
add integration tests around `CancelOrderAsync` and `SetProductTagsAsync`, which
are the two methods with the most branching; and add a background job to remove
image files whose database rows disappeared.