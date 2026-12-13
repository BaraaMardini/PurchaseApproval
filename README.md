# Purchase Approval — نقل ميزة «اعتماد أمر الشراء» من Odoo إلى .NET

نقل لميزة **Purchase Order Approval** (Odoo 20 Community، وحدة `purchase`) إلى معماريتك:
`Controller → static Service → static Data (ADO.NET) → SQL Server Stored Procedures`
مع `ApiResult<T>` و`ErrorType` و`@Message/@ErrorType OUTPUT` بنفس أسلوب `People`.


## 1. البنية

```
Database/
  01_Schema.sql          الجداول + View + Sequence  (يعيد إنشاء القاعدة PurchaseApprovalDb)
  02_SeedData.sql        مستخدمون، موردون، منتجات، حالات، إعدادات
  03_StoredProcedures.sql
  00_FullSetup.sql       تهيئة كاملة لقاعدة جديدة
  04_PurchaseLookups.sql  إضافة إجراءات القوائم إلى قاعدة موجودة
Src/
  Controllers/  PurchaseOrderController, PurchaseSettingsController
  Services/     PurchaseOrderService, CompanySettingsService, ApprovalPolicy (القواعد النقية)
  DataAccessLayer/  ADO.NET + Stored Procedures لكل مورد
  DTOs/         PurchaseOrderDTOs.cs
  ApiResult.cs / ApiResponseHelper.cs / enErrorType.cs / ErrorTypeMapper.cs / ConnectionString.cs
Tests/          ApprovalPolicyTests (بدون قاعدة) + PurchaseApprovalTests (مع SQL Server)
Demo/           demo-scenarios.http
```

### مسارات القوائم

- المستخدمون: `GET /api/users` ← `UserController` → `UserService` → `UserData` → `SP_GetAllActiveUsers`.
- الموردون: `GET /api/vendors` ← `VendorController` → `VendorService` → `VendorData` → `SP_GetAllVendors`.
- المنتجات: `GET /api/products` ← `ProductController` → `ProductService` → `ProductData` → `SP_GetAllProducts`.
- المسار التجميعي `GET /api/purchase-lookups` ما زال متاحًا للعملاء الحاليين. واجهة React تستخدم مسارات الموارد الثلاثة.

## 2. الجداول (10 + View + Sequence)

| الجدول | الدور | مقابله في Odoo |
|---|---|---|
| `Roles`, `Users` | الهوية والأدوار (Buyer / Manager) — تبعية خارج الميزة | `res.users`, `group_purchase_manager` |
| `Vendors`, `Products` | تبعيات الكتالوج | `res.partner`, `product.product` |
| `PurchaseOrderStatuses` | draft / sent / to approve / purchase / cancel | `purchase_order.state` |
| `CompanySettings` | صف واحد: `ApprovalMode`, `ApprovalThreshold`, **`PreventSelfApproval`** | `res_company.po_double_validation*` |
| `PurchaseOrders` | الرأس + المبالغ + `ApprovedAt/ApprovedByUserID` | `purchase_order` (`date_approve`) |
| `PurchaseOrderLines` | البنود (مبالغ الأسطر Computed) | `purchase_order_line` |
| `PurchaseOrderLog` | سجل الانتقالات (من/إلى/من فعل) | Chatter |
| `vw_PurchaseOrders` | View للقراءة | — |

قيود مهمة: `CK_PurchaseOrders_Approved` (تاريخ الاعتماد موجود **فقط** عند الحالة purchase)، `CK_PurchaseOrders_Total`، `CompanySettings` صف واحد فقط.

## 3. خريطة القاعدة ← Odoo ← .NET ← الاختبار

أرقام الأسطر تم التحقق منها من ملفات `original-python` المرفوعة.

| القاعدة | في Odoo | في .NET | الاختبار |
|---|---|---|---|
| تحت الحد يُعتمد مباشرة، فوقه ينتظر | `purchase_order.py:708 button_confirm` + `:1332 _approval_allowed` | `PurchaseOrderService.ConfirmAsync` + `ApprovalPolicy.IsApprovalAllowed` | `SuccessPath_*`, `Baseline_TruthTable` |
| المبلغ = الحد يحتاج موافقة (`<` صارمة) | `:1339` | `ApprovalPolicy.RequiresApproval` (`>=`) | `Boundary_AmountEqualToLimit_*` |
| المدير فقط يوافق | `purchase_views.xml:117` (`groups=group_purchase_manager`) | `ApproveAsync` خطوة 1 → `Forbidden` | `Rejection_Buyer_CannotApprove_*` |
| الانتقال إلى purchase وتاريخ الاعتماد | `:698 button_approve` | `SP_TransitionPurchaseOrder` | `SuccessPath_LargeOrder_*` |
| لا اعتماد مرتين / حالة غير صالحة | الواجهة تخفي الزر فقط | `ApproveAsync/ConfirmAsync` → `InvalidState` + شرط `WHERE StatusID=@Expected` في الـ SP | `InvalidTransition_*` |
| الحد الافتراضي 5000 | `res_company.py:39` | `CompanySettings.ApprovalThreshold` | seed |
| القائمة الإعدادية للمدير | `purchase_views.xml:19` | `CompanySettingsService.UpdateSettingsAsync` | `NewRule_Switch_OnlyManagerCanChange` |
| **جديدة:** المدير لا يعتمد طلبه | (غير موجودة) | `ApprovalPolicy` السطر `PreventSelfApproval` | `NewRule_Before/After_*` |

### الفروقات المقصودة عن Odoo (للمقابلة)
1. Odoo يتجاهل بصمت `button_confirm` للطلب الذي ليس draft/sent، و`button_approve` يفلتر بصمت — عندنا **رفض صريح 409**.
2. حماية زر الموافقة في Odoo على مستوى **الواجهة** (الـ XML)؛ عندنا على مستوى **الخادم** (403).
3. عملة واحدة (Odoo يحوّل العملات)، وبنود الطلب لا تُعدَّل بعد الإنشاء (خارج النطاق).
4. الإلغاء مسموح فقط من draft / sent / to approve.

## 4. القاعدة الجديدة
> إذا كان الاعتماد مطلوباً (two_step والمبلغ ≥ الحد) فلا يجوز لمن أنشأ الطلب أن يعتمده.

- مفتاحها `CompanySettings.PreventSelfApproval` (الافتراضي **0** = سلوك Odoo الأصلي) وتُفعَّل عبر `PUT api/purchase-settings` من مدير.
- قبلها: المدير ينشئ ويؤكد طلب 9,936 فيصير purchase مباشرة (P00017 في تجربتك). بعدها: ينتظر، واعتماده الذاتي 403، ومدير آخر يعتمده.
- لا تؤثر على الطلبات تحت الحد ولا على one_step.
- طبقها في الـ Git كـ commit منفصل ليظهر الفرق (الملف الوحيد المتأثر منطقياً: `ApprovalPolicy.cs`، وسطر واحد).

## 5. التشغيل المحلي

المتطلبات هي .NET SDK 8 وSQL Server 2016 SP1+ أو LocalDB وNode.js 22.12+ وnpm. الوحدة تستخدم قاعدة SQL Server الخاصة بها ويمكن تشغيلها مستقلة عن Odoo.

1. شغّل `Database/00_FullSetup.sql` في SSMS أو عبر `sqlcmd`. السكربت ينشئ قاعدة `PurchaseApprovalDb` ويعيد إنشاء جداول المشروع إذا كانت القاعدة موجودة. استخدمه على قاعدة عرض فارغة أو بيانات تجريبية قابلة للاستبدال.
   عند تحديث قاعدة موجودة، اخترها في SSMS وشغّل `Database/04_PurchaseLookups.sql` فقط لإضافة الإجراءات الجديدة مع الحفاظ على الجداول والبيانات.
2. إعداد الاتصال الافتراضي يستخدم LocalDB ومصادقة Windows. عند استخدام خادم آخر، عيّن `ConnectionStrings__PurchaseDb` محليًا في بيئتك.
3. من جذر المستودع شغّل الواجهة الخلفية:

   ```powershell
   dotnet run --project Src/PurchaseApproval.Api.csproj
   ```

   واجهة Swagger متاحة على [localhost:49224/swagger](http://localhost:49224/swagger). يحتوي `Demo/demo-scenarios.http` على سيناريو API قابل للتكرار.

4. من نافذة ثانية شغّل الواجهة الأمامية:

   ```powershell
   cd frontend
   npm ci
   npm run dev -- --port 5174
   ```

   افتح [localhost:5174](http://localhost:5174). حسابات العرض موجودة في البيانات التجريبية.

### الاختبارات

```powershell
dotnet test Tests/PurchaseApproval.Tests.csproj
```

لتشغيل اختبارات التكامل، أنشئ قاعدة اختبار منفصلة. نفّذ نسخة من `Database/00_FullSetup.sql` بعد استبدال اسم القاعدة `PurchaseApprovalDb` بـ`PurchaseApprovalDb_Test`، ثم شغّل الاختبارات في نفس نافذة PowerShell:

```powershell
$env:PURCHASE_TEST_CONNECTION = 'Server=(localdb)\MSSQLLocalDB;Database=PurchaseApprovalDb_Test;Integrated Security=True;TrustServerCertificate=True'
dotnet test Tests/PurchaseApproval.Tests.csproj
Remove-Item Env:PURCHASE_TEST_CONNECTION
```

اختبارات التكامل تنظّف جداول الطلبات. عند غياب متغير الاتصال، يتخطّاها مشغّل الاختبارات ويشغّل اختبارات القواعد فقط.

### تقارير التسليم

- [تقرير اختيار النظام والميزة](Reports/NM-010-report-1-erp-selection.html)
- [تقرير تحليل الميزة وخطة فصلها](Reports/NM-010-report-2.html)

افتح ملفات HTML محليًا في المتصفح بعد تنزيل المستودع. شعار التقرير الثاني ومجلد `evidence` موجودان بجانب ملف HTML.

## 6. الهوية (تبعية خارج الميزة)
لا يوجد تسجيل دخول: المستخدم الفاعل يأتي من الهيدر `X-User-Id` (1 buyer، 2 admin مدير، 3 manager2 مدير) ويُقرأ دوره من جدول `Users`. في نظام حقيقي يُستبدل بـ JWT/Identity ويبقى `UserData` هو نقطة الربط الوحيدة.

## 7. ترخيص الكود المُعاد استخدامه
لم يُنسخ أي كود من Odoo. المنطق أُعيدت كتابته من فهم السلوك فقط، ومصدره LGPL-3.0 (https://github.com/odoo/odoo). وثّق ذلك في التقرير 2.
