# نتيجة النقل إلى ASP.NET Core MVC

المصدر: C:\Users\user\Desktop\masterpice
المشروع الجديد: C:\Users\user\Desktop\MasterpieceMVC
الحل: MasterpieceMVC.sln (والحل الأصلي الذي أنشأه Visual Studio بصيغة slnx ما زال موجودًا).

## البنية

MasterpieceMVC/
- Controllers/: Home, Public, Parent, Specialist, Admin, Meeting.
- Views/: ستة مجلدات مقابلة، تحتوي 75 Razor View.
- Views/Shared/_Layout.cshtml: هيكل HTML المشترك وHead وBody لكل صفحة.
- Views/Shared/_HomeFooter1.cshtml: الفوتر المطابق المشترك بين صفحات الهوم.
- Views/Shared/_IdentityLayout.cshtml: Layout القالب المنفصل لصفحات Identity، دون إدخال Bootstrap إلى تصميم الموقع الأصلي.
- wwwroot/: home, public, parent, specialist, admin, shared, meetingZoom؛ وملفا session-finance المشتركان.
- Areas/Identity/, Data/ApplicationDbContext.cs, Data/Migrations/: إعدادات Individual Accounts الأصلية للمشروع الجديد.
- Migration/: الخطة، البصمات، خريطة الصفحات، تقارير التحقق واختبارات النقل.

## التغييرات اللازمة

حوّلت 75 صفحة HTML إلى cshtml مع الحفاظ على المحتوى ومعرّفات العناصر والكلاسات وترتيب السكربتات والستايلات. خرج هيكل المستند إلى Layout مشترك، واستُخرج فوتر متطابق إلى Partial. بقيت القوائم التي ينشئها JavaScript كما هي لمنع إنشاء قوائم مزدوجة.

تحوّلت الروابط الصريحة البسيطة بين الصفحات إلى asp-controller وasp-action؛ بقيت روابط query/hash والروابط المبنية داخل JavaScript كما هي. مسارات مثل /parent/activities.html هي الآن Routes إلى Actions تعرض Razor Views، وليست ملفات HTML منشورة. هذا يحافظ على فحوص location.pathname في السكربتات وروابط المعاينة.

نسخت 491 أصلًا ثابتًا. احتُفظ ببنية مجلداتها لتبقى مراجع CSS والصور والاستيرادات صحيحة. تعديل JavaScript الوحيد في النسخة الجديدة هو تحويل المعاينة المباشر دون window.stop/document.open/document.write؛ الهدف تجنب تدمير DOM المستخدم من سكربتات قيد التنفيذ. اختباره نجح. أُزيلت أدوات التشخيص المؤقتة بعد المراجعة.

فُصل Layout الخاص بـIdentity وأُضيف UseAuthentication قبل UseAuthorization وUseStaticFiles. أُنشئ ملف sln تقليدي إضافي، ولم تُغيّر نسخ حزم EF أو TargetFramework.

## التحقق

- restore وbuild: ناجحان على .NET 10، صفر أخطاء تجميع.
- ظهرت تحذيرات NU1902 وNU1903 بشأن الحزمة الانتقالية System.Security.Cryptography.Pkcs 9.0.11 الموجودة ضمن اعتماديات المشروع الذي أنشأه Visual Studio. لم تُحدَّث الحزم أثناء النقل.
- جميع Routes للصفحات الـ75 استجابت HTTP 200. الصفحة الجذرية تحوّل إلى الهوم. صفحة Identity Login استجابت 200.
- فحص المراجع المحلية في HTML الناتج لم يجد أصولًا مفقودة؛ خريطة النتائج في verification.json.
- نجحت اختبارات الفرونت الـ32 على نسخة اختبار من الأصول الجديدة وHTML الناتج من MVC. نُقل اختبار مقارنة نص الاستبيان من Git إلى baseline ثابت حتى لا يحتاج المشروع الجديد مستودع الأصل.
- نجح اختبار redirect إضافي في Migration/tests/preview-redirect.test.cjs.
- جرت مقارنة عناوين الهوم وترتيب الستايلات والصورة المرئية مع الأصل. جُرّبت روابط التسجيل ونافذة الشروط ومعاينة الأهل وواجهتا الإدارة وإعداد المختص.
- جرى التحقق من بصمات 952 ملفًا في الأصل، ولم تتغير.

## حدود الفحص

ظهر خطأ MutationObserver في معاينة الأهل بالأصل وبنسخة MVC خلال المراجعة. أُضيف إصلاح تحويل واختبار له، لكن لا يُدّعى أن جميع أخطاء runtime أو جميع رحلات التطبيق اختُبرت بالكامل. سجل المتصفح تراكمي وأظهر الخطأ أثناء المحاولات السابقة؛ يلزم إعادة فحص شاملة بعد تشغيل Visual Studio. لم تُختبر اجتماعات Jitsi الخارجية أو الدفع الحقيقي أو إرسال البريد أو التسجيل الفعلي عبر Identity/SQL Server. لم يمكن تأكيد فحص عرض 375px لأن أداة المتصفح أبقت العرض عند 1280px رغم طلب تغييره؛ أُعيدت إعدادات العرض الافتراضية.

## Code First

بقي ApplicationDbContext المشتق من IdentityDbContext وحزم EF Core SQL Server وMigration الحسابات كما أنشأها القالب. لم تُنشأ قاعدة بيانات أو تُنفّذ Update-Database، ولم تُخترع كيانات أعمال. نماذج الموقع الأصلية وتسجيله التجريبي لا تزال تعمل بسلوك الفرونت السابق؛ لم تُربط تلقائيًا بـIdentity. هذا نقل للواجهات وتجهيز للباك إند، وليس إنجازًا لباك إند الأطفال والمختصين والحجوزات.

الخطوة التالية: تحديد كيانات المشروع وعلاقاتها ثم إضافتها إلى DbContext وإنشاء Migrations ومراجعتها، وبعدها تطبيقها على SQL Server الذي تختارينه. لا تشغلي Add-Migration أولية ثانية لحسابات Identity؛ Migration القالب موجودة أصلًا.

## ضمان استقلال النسختين

لم تُنسخ .git أو تُنفّذ أي أوامر Git/GitHub خلال النقل. لم يُعدّل أي ملف داخل المصدر. جميع ملفات العمل وتغييرات MVC موجودة داخل المشروع الجديد. بيانات المتصفح القديمة لا تنتقل تلقائيًا بين منفذ الموقع القديم ومنفذ MVC الجديد.
