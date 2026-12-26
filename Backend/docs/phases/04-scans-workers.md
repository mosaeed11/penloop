# Phase 4: بدء الفحص ومتابعة التقدم

**الهدف:** العميل يبدأ فحص، worker منفصل ينفذه، والتقدم يظهر لحظة بلحظة.

**محتاجة قبلها:** Phase 3.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST | `/api/v1/websites/{id}/scans` | بيتأكد من الدومين والتصريح والنطاق والحد الشهري، ولو في حاجة ناقصة بيرفض بـ `403` والسبب. لو تمام الفحص بيدخل الطابور |
| GET | `/api/v1/scans/{id}` | الحالة والمرحلة: recon ثم enumeration ثم testing ثم reporting |
| POST | `/api/v1/scans/{id}/cancel` | اللي في الطابور بيقف فورا، والشغال بيقف بأمان |
| hub | `/hubs/scans` | SignalR للتحديث اللحظي بدل الـ polling |
| POST | `/internal/workers/heartbeat` | الـ worker بيقول إنه شغال، وبياخد الأوامر المستنية |
| POST | `/internal/scans/claim` | أقدم فحص في الطابور، ومفيش اتنين workers ياخدوا نفس الفحص |
| POST | `/internal/scans/{id}/progress` | المرحلة الحالية |
| POST | `/internal/scans/{id}/findings` | الثغرات على دفعات (بتتخزن في Phase 6) |
| POST | `/internal/scans/{id}/complete`، `/fail`، `/cancelled` | نهاية الفحص. الـ `complete` لازم يبعت `tested`: قايمة الأماكن اللي اتفحصت فعلا |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `scans` | الفحص: الحالة، والمرحلة، والتصريح اللي اتنفذ بيه، والـ worker، وملخص النتيجة. فحص واحد نشط لكل مشروع |
| `workers` | الماكينات اللي بتفحص، والمفتاح متخزن hash |
| `worker_commands` | الأوامر اللي بتوصل للـ worker مع الـ heartbeat |
| `methodology_versions`، `methodology_tests` | الوثيقة حاطاهم في Phase 9، بس كل فحص مربوط بنسخة منهجية، فلازم يتعملوا هنا |

السكريبت: [04-scans-workers.sql](../../Database/SqlServer/04-scans-workers.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- مفيش جدول `scan_jobs` ولا Redis: جدول `scans` هو الطابور، والـ worker بيسحب منه.
- مفيش اشتراكات: الحد الشهري رقم في الإعدادات (`Scans:MonthlyLimitPerOrg`)، ودلوقتي مفيش حد.
- لو الـ worker وقع، الفحص بيرجع الطابور لوحده، وبعد 3 محاولات بيتقفل Failed.
- `tools/Penloop.FakeWorker` بيجرّب الدورة كلها بنتايج مختلقة عنوانها `[Simulated]`. الـ worker الحقيقي (Python) مش في الريبو ده.

## فاضل

- الاشتراكات والباقات: محتاجة قرار وجداول جديدة (TBD).

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Scans`، و`src/Penloop.Api/Features/Workers`
- القواعد والكيانات: `src/Penloop.Domain/Scans`، و`src/Penloop.Domain/Workers`، و`src/Penloop.Domain/Methodology`
- التستات: `tests/Penloop.Api.Tests/ScanTests.cs`، و`tests/Penloop.Api.Tests/RealtimeTests.cs`، و`tests/Penloop.Api.Tests/FakeWorkerTests.cs`
