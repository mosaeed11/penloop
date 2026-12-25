# Phase 4: بدء الفحص ومتابعة التقدم

**الهدف:** العميل يبدأ فحص، worker منفصل ينفذه، والتقدم يظهر لحظة بلحظة.

**محتاجة قبلها:** Phase 3.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST | `/api/projects/{id}/scans` | بيتأكد من الدومين والتصريح والنطاق والحد الشهري، ولو في حاجة ناقصة بيرفض بـ `403` والسبب. لو تمام الفحص بيدخل الطابور |
| GET | `/api/scans/{id}` | الحالة والمرحلة: recon ثم enumeration ثم testing ثم reporting |
| POST | `/api/scans/{id}/cancel` | اللي في الطابور بيقف فورا، والشغال بيقف بأمان |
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

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- مفيش جدول `scan_jobs` ولا Redis: جدول `scans` هو الطابور، والـ worker بيسحب منه.
- مفيش اشتراكات: الحد الشهري رقم في الإعدادات (`Scans:MonthlyLimitPerOrg`)، ودلوقتي مفيش حد.
- لو الـ worker وقع، الفحص بيرجع الطابور لوحده، وبعد 3 محاولات بيتقفل Failed.
- `tools/DnC.FakeWorker` بيجرّب الدورة كلها بنتايج مختلقة عنوانها `[Simulated]`. الـ worker الحقيقي (Python) مش في الفولدر ده.

## فاضل

- الاشتراكات والباقات: محتاجة قرار وجداول جديدة (TBD).

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/InternalEndpoints.cs`
- `src/DnC.Api/Endpoints/ScanEndpoints.cs`
- `src/DnC.Api/Realtime/HubSessions.cs`
- `src/DnC.Api/Realtime/ScansHub.cs`
- `src/DnC.Application/Scans/ScanContracts.cs`
- `src/DnC.Application/Workers/WorkerContracts.cs`
- `src/DnC.Domain/Methodology/MethodologyTest.cs`
- `src/DnC.Domain/Methodology/MethodologyVersion.cs`
- `src/DnC.Domain/Scans/Scan.cs`
- `src/DnC.Domain/Workers/Worker.cs`
- `src/DnC.Domain/Workers/WorkerCommand.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/ScanConfigurations.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221215750_AddScansWorkersAndFindings.cs`
- `src/DnC.Infrastructure/Scans/ScanCanceller.cs`
- `src/DnC.Infrastructure/Scans/ScanGate.cs`
- `src/DnC.Infrastructure/Scans/ScanMaintenance.cs`
- `src/DnC.Infrastructure/Scans/ScanOptions.cs`
- `src/DnC.Infrastructure/Scans/ScanService.cs`
- `src/DnC.Infrastructure/Workers/WorkerApi.cs`
- `src/DnC.Infrastructure/Workers/WorkerKeys.cs`
- `tests/DnC.Api.Tests/FakeWorkerTests.cs`
- `tests/DnC.Api.Tests/RealtimeTests.cs`
- `tests/DnC.Api.Tests/ScanKit.cs`
- `tests/DnC.Api.Tests/ScanTests.cs`
- `tests/DnC.Domain.Tests/ScanStateMachineTests.cs`
- `tools/DnC.FakeWorker/DnC.FakeWorker.csproj`
- `tools/DnC.FakeWorker/FakeScanWorker.cs`
- `tools/DnC.FakeWorker/Program.cs`
