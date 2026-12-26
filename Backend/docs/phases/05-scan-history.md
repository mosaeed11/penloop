# Phase 5: سجل الفحوصات والنتايج

**الهدف:** العميل يشوف كل فحوصات المشروع، وملخص كل واحد وإيه اللي اتغير فيه.

**محتاجة قبلها:** Phase 4، والأرقام بتيجي من Phase 6.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/v1/websites/{id}/scans` | الأحدث الأول، بفلتر بالحالة والتاريخ. أول فحص خلص بيتعلّم baseline |
| GET | `/api/v1/scans/{id}/result` | عدد الثغرات لكل خطورة، والجديد والمتصلّح والراجع عن الفحص اللي قبله |

## الداتابيز محتاجة إيه

مفيش جدول جديد، زي ما الوثيقة بتقول. المرحلة بتستخدم `scans` من Phase 4: أعمدة `Summary_*`، و`IsBaseline`، والـ index `IX_scans_ProjectId_QueuedAt`.

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- الملخص بيتحسب مرة واحدة لما الفحص يخلص ويتخزن في `scans`.
- أصغر مرحلة: الـ endpoints في `ScanEndpoints.cs` والمنطق في `ScanService.cs`، مع باقي كود الفحوصات.

## فاضل

- قايمة السجل مابترجعش رقم نسخة المنهجية. موجود في `GET /api/v1/scans/{id}`.

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Scans` (`ScanEndpoints.cs` و`ScanService.cs`)
- القواعد والكيانات: `src/Penloop.Domain/Scans`
- التستات: `tests/Penloop.Api.Tests/ScanTests.cs`
