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

    Order ..> OrderStatus : uses
```

## 2. علاقات متعدد-لمتعدد (Many-to-Many) عبر كيانات وسيطة

المشروع يحقّق علاقتي Many-to-Many باستخدام **Junction Entities** تحمل بيانات إضافية (الكمية والسعر)، وهو النمط الموصى به في EF Core عندما تحتاج العلاقة حقولاً خاصة:

| العلاقة | الكيان الوسيط | الحقول الإضافية |
|---------|---------------|------------------|
| `Order` ↔ `Product` | `OrderItem` | `Quantity`, `UnitPrice`, `Subtotal`, `ProductName` (لقطة تاريخية) |
| `Cart` ↔ `Product` | `CartItem` | `Quantity`, `UnitPrice`, `AddedAt` |

```mermaid
erDiagram
    ORDERS ||--o{ ORDER_ITEMS : contains
    PRODUCTS ||--o{ ORDER_ITEMS : appears_in
    CARTS ||--o{ CART_ITEMS : contains
    PRODUCTS ||--o{ CART_ITEMS : appears_in
```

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