# DarMir Furniture — مخطط الفئات (Class Diagram)

يوثّق هذا الملف كيانات قاعدة البيانات والعلاقات بينها كما هي معرّفة في `Models/` و`Data/ApplicationDbContext.cs`.

## 1. مخطط الكيانات والعلاقات

```mermaid
classDiagram
    direction LR

    class ApplicationUser {
        +string Id
        +string FirstName
        +string LastName
        +string Email
        +string Phone
        +string City
        +string Address
        +string ShippingAddress
        +DateTime CreatedAt
        +bool IsActive
    }

    class Category {
        +int Id
        +string Name
        +string Description
        +string ImageUrl
        +bool IsActive
        +int DisplayOrder
        +DateTime CreatedAt
    }

    class Brand {
        +int Id
        +string Name
        +string Description
        +string LogoUrl
        +string Website
        +bool IsActive
        +DateTime CreatedAt
    }

    class Product {
        +int Id
        +string Name
        +string Description
        +decimal Price
        +decimal DiscountPrice
        +string Material
        +string Color
        +double Width
        +double Height
        +double Depth
        +double Weight
        +int StockQuantity
        +int ReorderLevel
        +int CategoryId
        +int BrandId
        +bool IsAvailable
        +bool IsFeatured
        +bool IsNew
        +DateTime CreatedAt
        +DateTime UpdatedAt
    }

    class ProductImage {
        +int Id
        +int ProductId
        +string ImageUrl
        +string AltText
        +bool IsPrimary
        +int DisplayOrder
        +DateTime CreatedAt
    }

    class Cart {
        +int Id
        +string UserId
        +DateTime CreatedAt
        +DateTime UpdatedAt
        +decimal Total
    }

    class CartItem {
        +int Id
        +int CartId
        +int ProductId
        +int Quantity
        +decimal UnitPrice
        +DateTime AddedAt
        +decimal Subtotal
    }

    class Order {
        +int Id
        +string UserId
        +string OrderNumber
        +string FullName
        +string Phone
        +string City
        +string Address
        +string ShippingAddress
        +decimal Subtotal
        +decimal ShippingCost
        +decimal Total
        +OrderStatus Status
        +string Notes
        +DateTime OrderDate
        +DateTime UpdatedAt
    }

    class OrderItem {
        +int Id
        +int OrderId
        +int ProductId
        +string ProductName
        +int Quantity
        +decimal UnitPrice
        +decimal Subtotal
    }

    class Review {
        +int Id
        +int ProductId
        +string UserId
        +int Rating
        +string Comment
        +DateTime CreatedAt
        +DateTime UpdatedAt
    }

    class Tag {
        +int Id
        +string Name
        +string Description
        +bool IsActive
        +DateTime CreatedAt
    }

    class ProductTag {
        +int ProductId
        +int TagId
        +DateTime AssignedAt
    }

    class OrderStatus {
        <<enumeration>>
        Pending
        Confirmed
        Processing
        Shipped
        Delivered
        Cancelled
    }

    ApplicationUser "1" -- "0..1" Cart : owns
    ApplicationUser "1" -- "0..*" Order : places
    ApplicationUser "1" -- "0..*" Review : writes

    Category "0..1" -- "0..*" Product : classifies
    Brand "0..1" -- "0..*" Product : manufactures

    Product "1" -- "0..*" ProductImage : has
    Product "1" -- "0..*" Review : receives

    Cart "1" -- "0..*" CartItem : contains
    Product "1" -- "0..*" CartItem : referenced by

    Order "1" -- "0..*" OrderItem : contains
    Product "1" -- "0..*" OrderItem : referenced by

    Product "1" -- "0..*" ProductTag : tagged by
    Tag "1" -- "0..*" ProductTag : applied to

    Order ..> OrderStatus : uses
```

### عدد الكيانات (Models Count)

المشروع يحقّق شرط «10 جداول على الأقل» بـ **12 كياناً** معرّفاً في مجلد `Models/`:

| # | الكيان | الملف | الدور |
|---|--------|-------|-------|
| 1 | `ApplicationUser` | `Models/ApplicationUser.cs` | مستخدم Identity موسَّع (اسم، هاتف، مدينة، عنوان) |
| 2 | `Category` | `Models/Category.cs` | تصنيف المنتجات |
| 3 | `Brand` | `Models/Brand.cs` | العلامة التجارية |
| 4 | `Product` | `Models/Product.cs` | المنتج (سعر، مخزون، أبعاد، مادة) |
| 5 | `ProductImage` | `Models/ProductImage.cs` | صور المنتج (رئيسية + ترتيب عرض) |
| 6 | `Cart` | `Models/Cart.cs` | سلة العميل |
| 7 | `CartItem` | `Models/CartItem.cs` | عنصر داخل السلة |
| 8 | `Order` | `Models/Order.cs` | الطلب وبيانات الشحن |
| 9 | `OrderItem` | `Models/OrderItem.cs` | عنصر داخل الطلب |
| 10 | `Review` | `Models/Review.cs` | مراجعة العميل للمنتج |
| 11 | `Tag` | `Models/Tag.cs` | وسم وصفي قابل لإعادة الاستخدام |
| 12 | `ProductTag` | `Models/ProductTag.cs` | كيان وسيط للعلاقة M:N بين المنتج والوسم |

> إضافةً إلى جداول ASP.NET Core Identity القياسية (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, …) التي يولّدها `IdentityDbContext<ApplicationUser>`.

## 2. أنواع العلاقات الثلاثة المطلوبة (1:1 / 1:N / M:N)

### 2.1 واحد-لواحد (One-to-One)

| العلاقة | الإعداد في `OnModelCreating` |
|---------|------------------------------|
| `ApplicationUser` ↔ `Cart` | `HasOne(c => c.User).WithOne(u => u.Cart).HasForeignKey<Cart>(c => c.UserId)` |

لكل مستخدم سلة واحدة على الأكثر، والمفتاح الأجنبي `Cart.UserId` موضوع على الطرف التابع عبر `HasForeignKey<Cart>`.

### 2.2 واحد-لمتعدد (One-to-Many)

| الطرف الرئيسي | الطرف التابع | المفتاح الأجنبي |
|---------------|--------------|-----------------|
| `Category` | `Product` | `Product.CategoryId` (اختياري) |
| `Brand` | `Product` | `Product.BrandId` (اختياري) |
| `Product` | `ProductImage` | `ProductImage.ProductId` |
| `Product` | `Review` | `Review.ProductId` |
| `Product` | `OrderItem` | `OrderItem.ProductId` |
| `ApplicationUser` | `Order` | `Order.UserId` |
| `ApplicationUser` | `Review` | `Review.UserId` |
| `Order` | `OrderItem` | `OrderItem.OrderId` |
| `Cart` | `CartItem` | `CartItem.CartId` |

### 2.3 متعدد-لمتعدد (Many-to-Many)

العلاقة الصريحة الأساسية هي **`Product` ↔ `Tag`** عبر الكيان الوسيط `ProductTag`:

```csharp
// مفتاح رئيسي مركّب يمنع تكرار نفس الوسم على نفس المنتج
modelBuilder.Entity<ProductTag>()
    .HasKey(pt => new { pt.ProductId, pt.TagId });

modelBuilder.Entity<ProductTag>()
    .HasOne(pt => pt.Product).WithMany(p => p.ProductTags)
    .HasForeignKey(pt => pt.ProductId).OnDelete(DeleteBehavior.Cascade);

modelBuilder.Entity<ProductTag>()
    .HasOne(pt => pt.Tag).WithMany(t => t.ProductTags)
    .HasForeignKey(pt => pt.TagId).OnDelete(DeleteBehavior.Cascade);
```

`ProductTag` يحمل حقلاً إضافياً هو `AssignedAt`، وهو ما يبرّر استخدام **Junction Entity صريح** بدلاً من الاتفاقية التلقائية (Skip Navigations) في EF Core.

كما توجد علاقتان M:N إضافيتان تُنفَّذان بالنمط نفسه لأنهما تحملان بيانات خاصة بالعلاقة (الكمية والسعر):

| العلاقة | الكيان الوسيط | الحقول الإضافية |
|---------|---------------|------------------|
| `Order` ↔ `Product` | `OrderItem` | `Quantity`, `UnitPrice`, `Subtotal`, `ProductName` (لقطة تاريخية للسعر والاسم) |
| `Cart` ↔ `Product` | `CartItem` | `Quantity`, `UnitPrice`, `AddedAt` |

```mermaid
erDiagram
    PRODUCTS ||--o{ PRODUCT_TAGS : tagged_by
    TAGS ||--o{ PRODUCT_TAGS : applied_to
    ORDERS ||--o{ ORDER_ITEMS : contains
    PRODUCTS ||--o{ ORDER_ITEMS : appears_in
    CARTS ||--o{ CART_ITEMS : contains
    PRODUCTS ||--o{ CART_ITEMS : appears_in
```

### 2.4 الفهارس الفريدة (Unique Indexes)

| الجدول | الفهرس | الغرض |
|--------|--------|-------|
| `Orders` | `IX_Orders_OrderNumber` على `OrderNumber` | منع تكرار رقم الطلب حتى مع طلبات متزامنة |
| `Reviews` | `IX_Reviews_ProductId_UserId` على `(ProductId, UserId)` | العميل يراجع المنتج مرة واحدة فقط |
| `Tags` | `IX_Tags_Name` على `Name` | منع تكرار اسم الوسم |
| `ProductTags` | المفتاح المركّب `(ProductId, TagId)` | منع تكرار الربط |

## 3. سلوك الحذف (Delete Behavior)

| العلاقة | السلوك | السبب |
|---------|--------|-------|
| `ApplicationUser` → `Cart` | Cascade | السلة بلا معنى بدون مالكها |
| `Cart` → `CartItem` | Cascade | عناصر السلة تابعة للسلة |
| `Product` → `ProductImage` | Cascade | الصور تابعة للمنتج |
| `Product` → `Review` | Cascade | المراجعة مرتبطة بمنتج قائم |
| `Order` → `OrderItem` | Cascade | عناصر الطلب تابعة للطلب |
| `Product` → `OrderItem` | Restrict | حماية سجل الطلبات من الضياع |
| `Product` → `CartItem` | Restrict | يُنظَّف برمجياً قبل حذف المنتج |
| `ApplicationUser` → `Order` | Restrict | الحفاظ على السجل المالي |
| `ApplicationUser` → `Review` | Restrict | تجنّب تعارض المسارات المتعدّدة |
| `Category` / `Brand` → `Product` | SetNull | حذف التصنيف/العلامة لا يحذف المنتجات |
| `Product` → `ProductTag` | Cascade | حذف المنتج يزيل روابط الوسوم فقط |
| `Tag` → `ProductTag` | Cascade | حذف الوسم يزيل روابطه دون حذف المنتجات |

## 4. طبقات التطبيق

```mermaid
flowchart TD
    A["Views (Razor)<br/>Client + Admin Area"] --> B["Controllers<br/>Home, Products, Cart, Orders, Account<br/>Admin: Dashboard, Products, Categories,<br/>Brands, Orders, Reviews, Reports"]
    B --> C["Services (Interfaces + Implementations)<br/>IProductService, ICartService, IOrderService,<br/>IReviewService, IReportService, IImageService,<br/>ICategoryService, IBrandService"]
    C --> D["ApplicationDbContext<br/>Entity Framework Core"]
    D --> E[("SQL Server<br/>DarMirFurnitureDb")]
    C --> F["wwwroot/uploads<br/>Image Storage"]
    B --> G["ASP.NET Core Identity<br/>Roles: Admin, Customer"]
    G --> D
```

> ملاحظة: ملف `ClassDiagram.drawio` في نفس المجلد يحتوي النسخة القابلة للتحرير (افتحه عبر <https://app.diagrams.net> أو إضافة Draw.io في VS Code).