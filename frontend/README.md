# واجهة اعتماد الشراء

واجهة عربية وإنجليزية لمشروع PurchaseApproval. اختَر اللغة من أعلى الصفحة.

من مجلد PurchaseApproval افتح نافذتين:

```powershell
dotnet run --project Src --no-launch-profile --urls http://localhost:49224
```

```powershell
cd frontend
npm ci
npm run dev
```

افتح http://localhost:5174. يستخدم Vite مسار /api للاتصال بـ http://localhost:49224.
يحتاج الخادم قاعدة PurchaseApprovalDb مهيأة حسب README المشروع. سكربت التهيئة الكامل يعيد إنشاء القاعدة، فاستخدمه مع قاعدة تجريبية جديدة.

تقرأ الواجهة المستخدمين والموردين والمنتجات من GET /api/purchase-lookups. زر تبديل المستخدم يستعمل هوية العرض التجريبي الموجودة في المشروع عبر X-User-Id.

زر إرسال طلب عرض السعر يغيّر حالته إلى مرسل عبر API المشروع.
