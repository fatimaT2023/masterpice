# رفيق (RAFIQ): الباك اند

منصة لمتابعة نمو الأطفال من الولادة لعمر 6 سنين. فيها ثلاثة أدوار:
- **أهل:** ملف الطفل، السجل الصحي، الأنشطة، الحجوزات، الرسائل، المساعد الذكي.
- **أخصائي:** المواعيد، التقارير، المتابعة مع الأهالي.
- **أدمن:** الموافقات، الحسابات، الدعم الفني، إعدادات المساعد، المحتوى.

## التقنيات

- ASP.NET Core MVC على .NET 10 (Controllers وRazor Views وViewModels، بدون Web API).
- EF Core 10، بأسلوب Code First، مع SQL Server وMigrations.
- ASP.NET Identity بثلاثة أدوار: Parent وSpecialist وAdmin. كل طلب POST محمي بـ Anti-Forgery Token.
- Ollama للمساعد الذكي: نموذج `qwen3.5:4b` أولًا، وإذا فشل `gemma3:4b`. التشغيل محلي ومجاني.
- الدفع عن طريق كليك (CliQ) على بيئة JoPACC التجريبية (Sandbox)، فلا تتحرك أموال حقيقية.

## هيكل المشروع

| المجلد | المحتوى |
|---|---|
| `Controllers/` | صفحات كل دور (`ParentController` وغيره)، وأكشنات الحفظ (`ParentDataController` و`SpecialistDataController` و`AdminDataController`)، و`SupportController` |
| `Services/` | قواعد العمل كلها، مثل `BookingService` و`MessagingService` و`NotificationService` و`AiAssistantService` و`SupportService` و`AdminContentService` |
| `Models/Entities/` | جداول قاعدة البيانات |
| `Data/` | `ApplicationDbContext` والـ Migrations وبيانات البداية (`SeedData/`) |
| `Views/` | صفحات Razor |
| `Views/Shared/_SessionBridge.cshtml` | يضع بيانات المستخدم من قاعدة البيانات داخل الصفحة عند رسمها |
| `wwwroot/shared/rafiq-data.js` | تقرأ منه سكربتات الصفحات بيانات السيرفر، ويرسل التعديلات لأكشنات MVC مع الـ Token |
| `tests/rafiq-check.js` | فحص شامل للمشروع (انظر تحت) |

## التشغيل لأول مرة

1. ثبّت SQL Server، أو استخدم SQL Server Express أو LocalDB. سلسلة الاتصال موجودة في `appsettings.json`، وقيمتها `Server=.;Database=RafiqDB`.
2. انسخ `MasterpieceMVC/appsettings.Development.example.json` باسم `appsettings.Development.json`، وضع فيه إيميلات وكلمات سر حسابات البداية (أدمن، أهل، أخصائي).
   هذا الملف لا يُرفع على GitHub.
3. افتح `MasterpieceMVC.sln` في Visual Studio، واختر الـ profile `http`، ثم اضغط Ctrl+F5.
   - قاعدة البيانات والجداول تُنشأ تلقائيًا (Migrations).
   - البيانات الأساسية تُضاف تلقائيًا: التخصصات، المراحل، المطاعيم، الأنشطة، الباقات، حسابات البداية.
4. يفتح الموقع على `http://localhost:5291`.

من سطر الأوامر:

```powershell
dotnet run --project MasterpieceMVC/MasterpieceMVC.csproj --launch-profile http
```

## المساعد الذكي (Ollama)

```powershell
ollama pull qwen3.5:4b
```

```powershell
ollama pull gemma3:4b
```

- يجب أن يكون Ollama شغالًا على `http://localhost:11434`. الإعدادات في `appsettings.json`، في قسم `Ai`.
- إذا لم يرد أي نموذج، يعرض المساعد إجابات جاهزة.
- قواعد الأمان (الطوارئ وقواعد الأدمن) ترد فورًا دون أن يُسأل النموذج.

## الدفع (CliQ عبر JoPACC)

- يتصل `JoPaccService` ببيئة JoPACC التجريبية باستخدام `HttpClient`، وقسم `JoPacc` في `appsettings.json` فيه العنوان والمسار. البيئة التجريبية لا تحتاج مفاتيح.
- `CheckoutService` و`CheckoutController` (مسار `parent/checkout`) ينفذان الدفع على خطوتين:
  1. **start:** يأخذ السيرفر المبلغ من قاعدة البيانات (سعر باقة Plus أو سعر الجلسة)، ويرسل طلب الدفع إلى JoPACC.
  2. **confirm:** يسأل السيرفر JoPACC عن حالة الطلب. إذا كانت `Accepted` بنفس المبلغ والمرجع، يُسجَّل الدفع في `Payments` بطريقة `cliq` ورقم JoPACC المرجعي، ثم تُفعَّل الباقة أو تُثبَّت الجلسة.
- كل محاولة دفع تُحفظ في جدول `PaymentAttempts`. تأكيد نفس الدفعة مرتين لا يسجّلها مرتين.
- المتصفح لا يرسل المبلغ أبدًا ولا يتصل بـ JoPACC، ولا يمكن تفعيل Plus أو تثبيت جلسة دون دفع مؤكَّد.
- **الدفع يحتاج إنترنت.** إذا لم تردّ JoPACC، تظهر رسالة "لم يُخصم أي مبلغ" ولا يُسجَّل شيء.

## الفحص الشامل

شغّل الموقع أولًا، ثم نفّذ من مجلد الـ Solution:

```powershell
node tests/rafiq-check.js http://localhost:5291
```

**ما يفحصه:**
- كل الصفحات لكل دور، ومنع كل دور من صفحات غيره.
- الدعم الفني.
- قاعدة معرفة المساعد وقواعد الأمان.
- المحتوى.
- تعيين المسؤول الأساسي عن الطفل.
- الدفع عبر JoPACC للاشتراك وللجلسة (يحتاج إنترنت).

**ما يحتاجه:** Node 18 أو أحدث، و`sqlcmd`، وقاعدة `RafiqDB` على نفس الجهاز.

ينشئ حسابات تجريبية `d7b_*@rafiq.test`، ويحذف كل ما أنشأه في النهاية.

## ما هو حقيقي وما هو محاكاة

- **حقيقي ومحفوظ في قاعدة البيانات:** الحسابات، العائلات والدعوات، ملفات الأطفال والسجلات الصحية، الحجوزات والتقارير، الرسائل والمتابعة، الإشعارات، المساعد، الدعم الفني، وكل قرارات الأدمن.
- **بيئة تجريبية:** الدفع عن طريق CliQ يمرّ فعليًا على JoPACC Sandbox ويرجع منها رقم مرجعي حقيقي، لكن لا تتحرك أموال.
- **محاكاة:** رسائل الدعوة بالبريد لا تُرسل حاليًا، ويشارك الأهل رابط الدعوة بأنفسهم.
- **الرسائل الجديدة:** تظهر عند فتح الصفحة أو تحديثها، وليس لحظيًا.

## وثائق إضافية

- `MasterpieceMVC/Migration/PAGE-MAPPING.md`: خريطة الصفحات إلى الـ Controllers والـ Views.
- `MasterpieceMVC/Migration/REPORT-AR.md`: تقرير تحويل الواجهات إلى MVC.
- `MasterpieceMVC/wwwroot/shared/SUPPORT-INTEGRATION.md`: تفاصيل الدعم الفني.
