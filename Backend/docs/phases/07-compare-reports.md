# Phase 7: المقارنة والتقرير

**الهدف:** العميل يعرف إيه اللي اتصلح وإيه اللي رجع، وياخد تقرير PDF.

**محتاجة قبلها:** Phase 6.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/v1/scans/{id}/compare?with=` | الفحص جنب فحص تاني، أو جنب اللي قبله لو `with` مش مبعوت: new وfixed وpersistent وreopened وregression |
| POST | `/api/v1/scans/{id}/report/generate` | بيبدأ بناء الـ PDF في الخلفية |
| GET | `/api/v1/scans/{id}/report/pdf` | تحميل الـ PDF لأعضاء المنظمة بس، أو `202` لو لسه بيتجهز |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `reports` | التقرير: نوعه، وحالته، ومكان الملف على الديسك، ومين طلبه |

السكريبت: [07-compare-reports.sql](../../Database/SqlServer/07-compare-reports.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- مفيش جدول `finding_history`: التاريخ بيتقرا من `scan_findings` (Phase 6).
- مفيش signed URL: التحميل من endpoint بيتأكد من المنظمة، والملف برّه `wwwroot`.
- Regression = اتصلحت ورجعت. Reopened = اتعلّمت false positive والخبير أكد إنها حقيقية. التعريف مستني تأكيد التيم.
- الـ PDF بمكتبة QuestPDF.

## فاضل

- التأكد إن رخصة QuestPDF Community تنفع للمشروع.

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Findings` (المقارنة)، و`src/Penloop.Api/Features/Reports`
- القواعد والكيانات: `src/Penloop.Domain/Reports`
- التستات: `tests/Penloop.Api.Tests/FindingAndReportTests.cs`
