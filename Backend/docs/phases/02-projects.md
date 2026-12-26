# Phase 2: لوحة العميل والمشاريع

**الهدف:** العميل يضيف مشاريعه ويشوف ملخصها، ومفيش منظمة تشوف حاجة تخص منظمة تانية.

**محتاجة قبلها:** Phase 1.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/v1/dashboard` | ملخص كل مشاريع المنظمة: آخر فحص، وعدد الثغرات حسب الخطورة، والـ regressions |
| GET | `/api/v1/websites` | مشاريع المنظمة بس، ومعاها بحث وصفحات |
| POST | `/api/v1/websites` | مشروع جديد، والدومين بتاعه بيبدأ unverified |
| GET | `/api/v1/websites/{id}` | التفاصيل والخط الزمني، و`nextStep` بيقول الخطوة الجاية: verify أو authorize أو scan أو wait_for_scan |
| PATCH | `/api/v1/websites/{id}` | الاسم والملاحظات بس. الدومين ليه endpoint لوحده في Phase 3 |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `projects` | المشروع: المنظمة، والاسم، والملاحظات، ومين عمله |

السكريبت: [02-projects.sql](../../Database/SqlServer/02-projects.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- `domain_status` مش عمود في `projects`: الحالة في جدول `domains` (Phase 3)، وبيتعمل صف فيه مع كل مشروع جديد.
- مشروع منظمة تانية بيرجّع `404` مش `403`، عشان مايكشفش إنه موجود.
- ملخص الفحص متخزن جاهز في `scans`، فالداشبورد مابيعدّش الثغرات كل مرة.
- الـ migration اسمها `AddProjects` وبتعمل `projects` و`domains` مع بعض، فمكانها هنا.

## فاضل

- أرشفة المشروع أو مسحه: محتاجة قرار (TBD).

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Websites` (الملفات اللي بتبدأ بـ `Project`)
- القواعد والكيانات: `src/Penloop.Domain/Projects`
- التستات: `tests/Penloop.Api.Tests/ProjectsTests.cs`
