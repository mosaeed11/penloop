# Phase 7: المقارنة والتقرير

**الهدف:** العميل يعرف إيه اللي اتصلح وإيه اللي رجع، وياخد تقرير PDF.

**محتاجة قبلها:** Phase 6.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/projects/{id}/compare?scan1=&scan2=` | فحصين جنب بعض: new وfixed وpersistent وreopened وregression |
| POST | `/api/scans/{id}/report/generate` | بيبدأ بناء الـ PDF في الخلفية |
| GET | `/api/scans/{id}/report` | تحميل الـ PDF لأعضاء المنظمة بس، أو `202` لو لسه بيتجهز |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `reports` | التقرير: نوعه، وحالته، ومكان الملف على الديسك، ومين طلبه |

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- مفيش جدول `finding_history`: التاريخ بيتقرا من `scan_findings` (Phase 6).
- مفيش signed URL: التحميل من endpoint بيتأكد من المنظمة، والملف برّه `wwwroot`.
- Regression = اتصلحت ورجعت. Reopened = اتعلّمت false positive والخبير أكد إنها حقيقية. التعريف مستني تأكيد التيم.
- الـ PDF بمكتبة QuestPDF.

## فاضل

- التأكد إن رخصة QuestPDF Community تنفع للمشروع.

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Domain/Findings/FindingComparison.cs`
- `src/DnC.Domain/Reports/Report.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221220527_AddReports.cs`
- `src/DnC.Infrastructure/Reports/ReportGenerator.cs`
- `src/DnC.Infrastructure/Reports/ReportOptions.cs`
- `src/DnC.Infrastructure/Reports/ReportService.cs`
- `src/DnC.Infrastructure/Scans/ScanResults.cs`
