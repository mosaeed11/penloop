# Phase 2: لوحة العميل والمشاريع

**الهدف:** العميل يضيف مشاريعه ويشوف ملخصها، ومفيش منظمة تشوف حاجة تخص منظمة تانية.

**محتاجة قبلها:** Phase 1.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/dashboard` | ملخص كل مشاريع المنظمة: آخر فحص، وعدد الثغرات حسب الخطورة، والـ regressions |
| GET | `/api/projects` | مشاريع المنظمة بس، ومعاها بحث وصفحات |
| POST | `/api/projects` | مشروع جديد، والدومين بتاعه بيبدأ unverified |
| GET | `/api/projects/{id}` | التفاصيل والخط الزمني، و`nextStep` بيقول الخطوة الجاية: verify أو authorize أو scan أو wait_for_scan |
| PATCH | `/api/projects/{id}` | الاسم والملاحظات بس. الدومين ليه endpoint لوحده في Phase 3 |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `projects` | المشروع: المنظمة، والاسم، والملاحظات، ومين عمله |

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- `domain_status` مش عمود في `projects`: الحالة في جدول `domains` (Phase 3)، وبيتعمل صف فيه مع كل مشروع جديد.
- مشروع منظمة تانية بيرجّع `404` مش `403`، عشان مايكشفش إنه موجود.
- ملخص الفحص متخزن جاهز في `scans`، فالداشبورد مابيعدّش الثغرات كل مرة.
- الـ migration اسمها `AddProjects` وبتعمل `projects` و`domains` مع بعض، فمكانها هنا.

## فاضل

- أرشفة المشروع أو مسحه: محتاجة قرار (TBD).

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/ProjectEndpoints.cs`
- `src/DnC.Application/Projects/ProjectContracts.cs`
- `src/DnC.Domain/Projects/Project.cs`
- `src/DnC.Infrastructure/Authorization/OrgMembershipHandler.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/ProjectConfigurations.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221214341_AddProjects.cs`
- `src/DnC.Infrastructure/Projects/ProjectReadModel.cs`
- `src/DnC.Infrastructure/Projects/ProjectService.cs`
- `tests/DnC.Api.Tests/ProjectKit.cs`
- `tests/DnC.Api.Tests/ProjectsTests.cs`
