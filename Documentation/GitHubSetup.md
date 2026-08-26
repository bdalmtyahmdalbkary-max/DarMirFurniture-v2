# رفع مشروع DarMir Furniture إلى GitHub

دليل خطوة بخطوة لاستيراد المشروع إلى مستودع GitHub جديد.

---

## 1. المتطلبات

| المتطلب | التحقق / التحميل |
|---------|------------------|
| Git مثبّت على الجهاز | `git --version` — وإلا حمّله من <https://git-scm.com/downloads> |
| حساب GitHub | <https://github.com/signup> |

اضبط هويتك في Git (مرة واحدة على الجهاز):

```bash
git config --global user.name "اسمك"
git config --global user.email "your-email@example.com"
```

---

## 2. تجهيز المشروع قبل الرفع

### 2.1 التأكد من وجود ملف `.gitignore`
المشروع يحتوي على ملف `.gitignore` في المجلد الجذر، وهو **ضروري جداً** لأنه يمنع رفع:
- مجلدات البناء `bin/` و`obj/` (حجمها كبير وتُنتَج تلقائياً).
- ملفات بيئة التطوير `.vs/` و`.vscode/`.
- ملفات الإعدادات الحساسة مثل `appsettings.Development.json` (تحتوي كلمات مرور قاعدة البيانات).
- ملفات قاعدة البيانات المحلية `*.mdf` و`*.ldf`.

### 2.2 التأكد من عدم وجود بيانات سرية
افتح `appsettings.json` وتأكد أن سلسلة الاتصال لا تحتوي كلمة مرور حقيقية. الأفضل استخدام LocalDB:

```json
"DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=DarMirFurnitureDb;Trusted_Connection=True;TrustServerCertificate=True"
```

> إن احتجت كلمة مرور فعلية، ضعها في `appsettings.Development.json` (المستثنى من Git) أو استخدم `dotnet user-secrets`.

### 2.3 تنظيف مخرجات البناء (اختياري لكن مستحسن)

```bash
dotnet clean
```

---

## 3. إنشاء المستودع على GitHub

1. سجّل الدخول إلى <https://github.com>.
2. اضغط زر **+** أعلى اليمين ثم **New repository**.
3. املأ البيانات:
   - **Repository name:** `DarMirFurniture`
   - **Description:** `ASP.NET Core 9 MVC e-commerce store for luxury furniture`
   - **Visibility:** `Public` أو `Private` بحسب رغبتك.
   - **مهم:** لا تُحدّد أي من `Add a README file` أو `Add .gitignore` أو `Choose a license` — لأن المشروع لديه ملفاته بالفعل، وتحديدها يسبب تعارضاً.
4. اضغط **Create repository**.
5. انسخ رابط المستودع الظاهر، مثل:
   `https://github.com/USERNAME/DarMirFurniture.git`

---

## 4. رفع المشروع (الطريقة الأولى: سطر الأوامر)

نفّذ الأوامر من **المجلد الجذر للمشروع** (المجلد الذي يحتوي على `.gitignore` ومجلد `DarMirFurniture`):

```bash
# 1) تهيئة مستودع Git محلي
git init

# 2) تسمية الفرع الرئيسي main
git branch -M main

# 3) إضافة كل الملفات (مع تجاهل ما في .gitignore)
git add .

# 4) التحقق مما سيُرفع فعلاً — تأكد من عدم ظهور bin/ أو obj/
git status

# 5) أول commit
git commit -m "Initial commit: DarMir Furniture ASP.NET Core 9 MVC store"

# 6) ربط المستودع البعيد (بدّل USERNAME باسم حسابك)
git remote add origin https://github.com/USERNAME/DarMirFurniture.git

# 7) الرفع
git push -u origin main
```

### المصادقة عند الرفع
GitHub **لا يقبل كلمة مرور الحساب** في سطر الأوامر. عند طلب `Password` استخدم **Personal Access Token**:

1. اذهب إلى <https://github.com/settings/tokens> → **Generate new token (classic)**.
2. اختر صلاحية **repo**، وحدّد مدة الصلاحية.
3. اضغط **Generate token** وانسخه فوراً (يظهر مرة واحدة فقط).
4. عند طلب كلمة المرور، الصق الـ Token.

بديل أسهل — استخدام **GitHub CLI**:

```bash
gh auth login
gh repo create DarMirFurniture --public --source=. --remote=origin --push
```

---

## 5. الطريقة الثانية: من Visual Studio 2022

1. افتح المشروع (`DarMirFurniture.sln` أو المجلد).
2. من القائمة العلوية: **Git** → **Create Git Repository**.
3. اختر **GitHub** كوجهة.
4. سجّل الدخول بحسابك عند الطلب.
5. اضبط اسم المستودع والوصف والخصوصية (Private/Public).
6. اضغط **Create and Push** — سيتم التهيئة والـ commit والرفع تلقائياً.

---

## 6. الطريقة الثالثة: من VS Code

1. افتح مجلد المشروع في VS Code.
2. من الشريط الجانبي اختر أيقونة **Source Control** (الفرع).
3. اضغط **Initialize Repository**.
4. اكتب رسالة الـ commit ثم اضغط **Commit**.
5. اضغط **Publish Branch** واختر **Publish to GitHub public/private repository**.

---

## 7. التحقق من نجاح الرفع

افتح صفحة المستودع في المتصفح وتأكد من ظهور:

```
✅ DarMirFurniture/          (كود المشروع)
✅ DarMirFurniture/Migrations/   (الهجرات — ضرورية لتشغيله على أجهزة أخرى)
✅ DarMirFurniture/Documentation/
✅ README.md
✅ .gitignore
❌ bin/  و  obj/              (يجب ألا تظهر)
```

> إن ظهرت `bin/` أو `obj/` فهذا يعني أن `.gitignore` أُضيف بعد `git add`. أصلح ذلك بـ:
> ```bash
> git rm -r --cached .
> git add .
> git commit -m "Apply .gitignore"
> git push
> ```

---

## 8. تحديث المشروع لاحقاً (بعد أي تعديل)

```bash
git add .
git commit -m "وصف مختصر للتعديل"
git push
```

---

## 9. تنزيل المشروع وتشغيله على جهاز آخر

هذه هي الخطوات التي سيتّبعها أي شخص يستلم المستودع:

```bash
git clone https://github.com/USERNAME/DarMirFurniture.git
cd DarMirFurniture/DarMirFurniture
dotnet restore
dotnet run
```

قاعدة البيانات تُنشأ تلقائياً عند أول تشغيل عبر الهجرات، ثم تُزرع البيانات الأولية.

---

## 10. مشكلات شائعة وحلولها

| المشكلة | الحل |
|---------|------|
| `remote origin already exists` | `git remote set-url origin <الرابط الجديد>` |
| `failed to push some refs` (المستودع غير فارغ) | `git pull origin main --allow-unrelated-histories` ثم `git push` |
| `Authentication failed` | استخدم Personal Access Token بدل كلمة المرور |
| `src refspec main does not match any` | لم تعمل commit بعد — نفّذ `git commit` أولاً |
| الملفات المرفوعة كبيرة جداً | تأكد أن `.gitignore` يستثني `bin/` و`obj/` |
| رفعت كلمة مرور بالخطأ | غيّر كلمة المرور فوراً، ثم أزل الملف: `git rm --cached appsettings.Development.json` وأضفه إلى `.gitignore` |