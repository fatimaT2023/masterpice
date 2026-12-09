# MasterpieceMVC

نسخة MVC مستقلة من واجهات رفيق، على .NET 10 مع إعداد Individual Accounts وEF Core Code First الموجود في القالب.

## الفتح في Visual Studio

1. افتحي C:\Users\user\Desktop\MasterpieceMVC\MasterpieceMVC.sln.
2. إذا كانت النسخة القديمة من المشروع مفتوحة في Visual Studio، وافقي على Reload عند ظهور تنبيه الملفات الخارجية، أو أغلقي الحل وافتحيه من جديد.
3. اختاري MasterpieceMVC كـStartup Project.
4. اختاري profile باسم http ثم Ctrl+F5. يبدأ الموقع من الهوم تلقائيًا على http://localhost:5291.
5. ملف https متاح كذلك كما أنشأه Visual Studio، ويحتاج شهادة تطوير موثوقة على جهازك؛ التحقق الحالي أجري عبر http.

## التشغيل من Terminal

من مجلد Solution:

```sh
dotnet restore MasterpieceMVC.sln
dotnet build MasterpieceMVC.sln
dotnet run --project MasterpieceMVC/MasterpieceMVC.csproj --launch-profile http
```

## الوثائق والاختبارات

- Migration/REPORT-AR.md: ما نُقل، ما تغيّر، التحقق وحدوده وحالة Code First.
- Migration/PAGE-MAPPING.md: خريطة جميع الصفحات إلى Controllers وViews.
- Migration/verification.json: فحص Routes والأصول وبصمات الأصل.
- node --test MasterpieceMVC/Migration/tests/*.test.cjs: اختبار تحويل المعاينة، من مجلد Solution.
- من MasterpieceMVC/Migration/FrontendFixture: node --test tests/*.test.cjs لاختبارات لقطة النقل. هذه لقطة تحقق وليست مصدر صفحات التطبيق؛ مصدر الواجهات الحي في Views والأصول في wwwroot.

نجاح نقل الواجهات لا يعني ربط الحسابات أو بيانات الأطفال والحجوزات بقاعدة البيانات بعد. تفاصيل هذا الفصل في التقرير.
