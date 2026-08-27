# DarMir Furniture — متجر الأثاث والديكور الفاخر

تطبيق ويب متكامل للتجارة الإلكترونية مبني بـ **ASP.NET Core 9 MVC** + **Entity Framework Core** + **SQL Server** + **ASP.NET Core Identity**.

---

## التشغيل السريع (Quick Start)

```bash
cd DarMirFurniture
dotnet restore
dotnet run
```

التطبيق يُنشئ قاعدة البيانات تلقائياً عند أول تشغيل عبر تنفيذ الهجرات (`Database.MigrateAsync()`) ثم يزرع البيانات الأولية.
افتح العنوان الظاهر في الطرفية (مثل `https://localhost:7167`).

> إن كان لديك SQL Server غير LocalDB، عدّل `ConnectionStrings:DefaultConnection` في `appsettings.json` أولاً.

### الحسابات الافتراضية

| الدور | البريد | كلمة المرور |
|-------|--------|-------------|
| Admin | `admin@darmir.com` | `Admin@123` |
| Customer | `customer@darmir.com` | `Customer@123` |

لوحة الإدارة على المسار `/Admin`.

---

## التقنيات المستخدمة

| الطبقة | التقنية |
|--------|---------|
| Framework | ASP.NET Core 9 MVC (Razor Views) |
| ORM | Entity Framework Core 9 (Code First + Migrations + Fluent API) |
| قاعدة البيانات | SQL Server / LocalDB |
| المصادقة والصلاحيات | ASP.NET Core Identity (أدوار: Admin / Customer) |
| الواجهة | Bootstrap 5 + Font Awesome 6 + CSS مخصص |
| تخزين الصور | نظام ملفات محلي تحت `wwwroot/uploads` |

---

## الميزات المنفّذة

### قاعدة البيانات والعلاقات
- **12 كياناً:** `ApplicationUser`, `Category`, `Brand`, `Product`, `ProductImage`, `Tag`, `ProductTag`, `Cart`, `CartItem`, `Order`, `OrderItem`, `Review`.
- **One-to-One:** `ApplicationUser` ↔ `Cart`.
- **One-to-Many:** `Category`→`Product`, `Brand`→`Product`, `Product`→`ProductImage`, `Product`→`Review`, `User`→`Order`, `Order`→`OrderItem`, `Cart`→`CartItem`.
- **Many-to-Many (خالصة):** `Product` ↔ `Tag` من خلال جدول الوصل `ProductTag` بمفتاح مركّب (`ProductId`, `TagId`) وعمود إضافي `AssignedAt`.
- **Many-to-Many مع بيانات إضافية:** `Order`↔`Product` من خلال `OrderItem`، و`Cart`↔`Product` من خلال `CartItem` (يحملان الكمية والسعر).
- **Migrations جاهزة** في مجلد `Migrations/` لإنشاء القاعدة على أي جهاز جديد.
- **سلوك حذف مدروس:** `Cascade` للتوابع، `Restrict` لحماية سجل الطلبات، `SetNull` للتصنيف/العلامة.

### المصادقة والصلاحيات
- تسجيل ودخول وخروج وإدارة ملف شخصي.
- دورين: `Admin` (وصول كامل للوحة الإدارة) و`Customer`.
- حماية منطقة الإدارة بـ `[Authorize(Roles = "Admin")]`، وصفحة `AccessDenied` مخصصة.

### البيانات الأولية (Seeding)
`Services/SeedData.cs` — عملية **idempotent** تُنشئ: الأدوار، حسابي Admin/Customer، 8 تصنيفات، 5 علامات تجارية، 8 منتجات مع صور، **وسوماً مع روابطها في `ProductTags`**، طلباً مكتملاً، و3 مراجعات (لتعمل التقارير والتصفية بالوسوم من أول تشغيل). كل خطوة محميّة بفحص `AnyAsync()` فلا تتكرّر البيانات عند إعادة التشغيل.

### عمليات CRUD
| الكيان | إنشاء | قراءة | تعديل | حذف |
|--------|:-----:|:-----:|:-----:|:---:|
| Products | ✅ | ✅ | ✅ | ✅ (محمي إن وُجدت طلبات) |
| Categories | ✅ | ✅ | ✅ | ✅ |
| Brands | ✅ | ✅ | ✅ | ✅ |
| Tags | ✅ | ✅ | ✅ | ✅ |
| Orders | ✅ (Checkout) | ✅ | ✅ (تحديث الحالة) | ✅ (إلغاء منطقي Soft Delete) |
| Reviews | ✅ | ✅ | ✅ | ✅ |
| CartItems | ✅ | ✅ | ✅ | ✅ |

### إدارة الصور
- رفع صور متعددة للمنتج، وأول صورة تصبح الرئيسية تلقائياً.
- التحقق من الامتداد ونوع المحتوى والحجم (JPG/JPEG/PNG/WebP، بحد 5 ميجابايت)، مع رسائل خطأ واضحة.
- حذف الملف الفيزيائي عند حذف/استبدال الصورة (لا ملفات معلّقة)، مع حماية من Path Traversal.
- ترقية صورة بديلة تلقائياً عند حذف الصورة الرئيسية.

### إدارة الوسوم (Tags) وربطها بالمنتجات
- CRUD كامل للوسوم في لوحة الإدارة، مع **اسم فريد** وعدّاد للمنتجات المرتبطة بكل وسم.
- ربط الوسوم بالمنتج عبر مربّعات اختيار في نموذج الإضافة/التعديل، والوسوم الحالية محدَّدة مسبقاً عند التعديل.
- المزامنة تُجرى بمقارنة الاختيارات المرسلة مع الصفوف الحالية في `ProductTags` (إضافة/إزالة فقط ما تغيّر) مع تجاهل أي معرّف غير موجود.
- في المتجر: **تصفية حسب الوسم** عبر `Any()` على جدول الوصل، وشارات الوسوم على بطاقة المنتج وصفحة التفاصيل.

### الطلبات والإلغاء المنطقي (Soft Delete)
- دورة حياة الطلب: `Pending → Confirmed → Processing → Shipped → Delivered` أو `Cancelled`.
- **لا حذف فعلي للطلبات:** الإلغاء يضبط الحالة على `Cancelled` ويُرجع الكميات إلى المخزون، مع بقاء الطلب وعناصره للتقارير.
- التحقق من الملكية داخل طبقة الخدمات: العميل يلغي طلباته فقط، ومحاولة الوصول لطلب عميل آخر تُعيد `404`.
- الطلبات المشحونة أو المسلَّمة لا تُلغى، وتحديث الحالة إلى `Cancelled` يستدعي نفس المسار فلا تُرجَع الكميات مرّتين.
- التقارير تستثني الطلبات الملغاة من كل حسابات المبيعات.

### التصفية والاستعلامات (LINQ)
- **Row-level:** `Where()` للبحث النصي والتصنيف والعلامة والوسم ونطاق السعر والتوفر.
- **Column-level:** `Select()` لإسقاط الأعمدة إلى ViewModels في صفحات القوائم (بدون `Include`).
- **Eager Loading:** `Include()` + `ThenInclude()` في صفحات التفاصيل (الصور، المراجعات→المستخدم، الوسوم→الوسم) لتفادي مشكلة N+1.
- ترتيب متعدد، وترقيم صفحات يحفظ كل الفلاتر المختارة.

### التقارير
- **Dashboard:** إحصائيات شاملة + أحدث الطلبات + أفضل المنتجات.
- **Sales Report:** الإجمالي/العدد/المتوسط + المبيعات اليومية مع تصفية بالتاريخ.
- **Product Report:** الأكثر مبيعاً، التصنيفات الرائجة، تنبيه المخزون المنخفض.
- **Customer Report:** أفضل العملاء وأحدث المسجّلين.
- كل التجميعات مكتوبة بصيغة قابلة للترجمة إلى SQL بواسطة EF Core.

### التحقق من صحة البيانات (Validation)
Data Annotations على الكيانات وViewModels (`Required`, `StringLength`, `Range`, `EmailAddress`, `Phone`, `Url`, `Compare`) + تحقق من جهة الخادم والعميل عبر `_ValidationScriptsPartial`.

---

## هيكل المشروع

```
DarMirFurniture/
├── Program.cs                  # DI، Identity، Pipeline، تنفيذ الهجرات والزراعة
├── appsettings.json            # سلسلة الاتصال والإعدادات
├── Migrations/                 # هجرات EF Core (InitialCreate + Snapshot)
├── Data/
│   └── ApplicationDbContext.cs # DbSets + Fluent API للعلاقات
├── Models/                     # الكيانات (12 كياناً بما فيها Tag و ProductTag)
├── ViewModels/                 # نماذج العرض والفلاتر والتقارير
├── Services/                   # منطق الأعمال (Interface + Implementation) + SeedData
├── Controllers/                # Home, Products, Cart, Orders, Account
├── Areas/Admin/                # لوحة الإدارة (Controllers + Views + _AdminLayout)
├── Views/                      # واجهة العميل + Shared partials
├── wwwroot/                    # css, js, uploads (صور المنتجات/التصنيفات/العلامات)
└── Documentation/
    ├── ProjectOverview.md      # النظرة العامة والمعمارية والأهداف ومجال المشكلة
    ├── ClassDiagram.md         # مخطط الفئات (Mermaid) + جدول العلاقات وسلوك الحذف
    ├── ClassDiagram.drawio     # النسخة القابلة للتحرير (draw.io)
    ├── UserGuide.md            # دليل المستخدم الكامل (تشغيل + عميل + مدير + مشكلات شائعة)
    ├── TechnicalExplanation.md # شرح القرارات التقنية (العلاقات، الاستعلامات، الحماية، الإلغاء)
    ├── TechnicalDiscussionQuestions.md # أسئلة وأجوبة المناقشة التقنية
    ├── RequirementsCompliance.md       # مصفوفة مطابقة متطلبات التقييم
    └── GitHubSetup.md          # خطوات رفع المشروع إلى GitHub
```

---

## التوثيق

- **[Documentation/ProjectOverview.md](Documentation/ProjectOverview.md)** — النظرة العامة، المعمارية، الأهداف، مجال المشكلة، وقواعد العمل.
- **[Documentation/UserGuide.md](Documentation/UserGuide.md)** — دليل التشغيل خطوة بخطوة، دليل العميل، دليل المدير، وحل المشكلات.
- **[Documentation/TechnicalExplanation.md](Documentation/TechnicalExplanation.md)** — شرح القرارات التقنية: العلاقات، `Include`/`ThenInclude` مقابل `Select`، التصفية والترتيب والتقسيم، الحماية، رفع الملفات، والإلغاء المنطقي.
- **[Documentation/TechnicalDiscussionQuestions.md](Documentation/TechnicalDiscussionQuestions.md)** — أسئلة وأجوبة المناقشة التقنية مع الإحالة إلى الكود.
- **[Documentation/RequirementsCompliance.md](Documentation/RequirementsCompliance.md)** — مصفوفة مطابقة كل بند من متطلبات التقييم مع دليله في الكود.
- **[Documentation/ClassDiagram.md](Documentation/ClassDiagram.md)** — مخطط الفئات والعلاقات وسلوك الحذف وطبقات التطبيق.
- **Documentation/ClassDiagram.drawio** — يُفتح عبر <https://app.diagrams.net> أو إضافة Draw.io في VS Code.
- **[Documentation/GitHubSetup.md](Documentation/GitHubSetup.md)** — خطوات رفع المشروع إلى GitHub (سطر الأوامر / Visual Studio / VS Code) وحل مشكلات الرفع.

---

## أوامر مفيدة

```bash
dotnet build                       # بناء المشروع
dotnet run                         # تشغيل (ينفّذ الهجرات والزراعة تلقائياً)
dotnet ef database update          # تطبيق الهجرات يدوياً
dotnet ef database drop -f         # حذف قاعدة البيانات للبدء من جديد
dotnet ef migrations add <Name>    # إضافة هجرة بعد تعديل الكيانات
dotnet dev-certs https --trust     # الوثوق بشهادة HTTPS للتطوير
```