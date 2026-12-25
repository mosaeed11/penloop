# Phase 9: لوحة الأدمن

**الهدف:** فريق المنصة يراقب الـ workers والفحوصات، ويدير المستخدمين والمنهجية وطلبات الخبراء.

**محتاجة قبلها:** Phase 4 و8.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/admin/overview` | أرقام عامة: الـ workers والطابور والفحوصات الفاشلة |
| GET, POST | `/api/admin/workers` | الـ workers وحالتهم، وتسجيل worker جديد (المفتاح بيظهر مرة واحدة) |
| GET | `/api/admin/workers/{id}` | استهلاكه، وآخر فحوصاته، وآخر أوامره |
| POST | `/api/admin/workers/{id}/actions` | أوامر من قايمة ثابتة بس: stop_scan وrestart_worker وdisable_worker وenable_worker |
| POST | `/api/admin/workers/{id}/rotate-key` | مفتاح جديد، والقديم بيقف فورا |
| GET | `/api/admin/scans` | فحوصات كل المنظمات |
| GET, PATCH | `/api/admin/users` | المستخدمين، وتغيير الدور، والإيقاف |
| GET, POST, PATCH, DELETE | `/api/admin/methodology` | نسخ المنهجية واختباراتها، والنشر. المنشور مابيتعدلش |
| GET, POST | `/api/admin/expert-requests`، `/{id}/assign` | الطلبات، وتعيين خبير وإشعاره |
| GET | `/api/admin/audit` | سجل الأحداث، قراءة بس |

## الداتابيز محتاجة إيه

مفيش جداول جديدة هنا. `workers` و`methodology_versions` و`methodology_tests` اتعملوا في Phase 4 لأن الفحص محتاجهم. المرحلة بتضيف index واحد بس، بيضمن مسودة منهجية واحدة في نفس الوقت.

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- كل المسارات محتاجة دور الأدمن، وكل أمر وتعديل بيتسجل في `audit_logs`.
- لما تنزل منهجية أحدث، المشروع بيرجّع `needsReassessment`، والتصريح الحالي بيفضل زي ما هو.
- أول أدمن بيتعمل من command line على السيرفر، مفيش endpoint لده.

## فاضل

- logs الـ worker نفسها مش بتظهر، بس استهلاكه وأوامره.
- محتوى المنهجية الحقيقي (TBD).

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/AdminEndpoints.cs`
- `src/DnC.Application/Admin/AdminContracts.cs`
- `src/DnC.Infrastructure/Admin/AdminService.cs`
- `src/DnC.Infrastructure/Admin/MethodologyAdminService.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221223336_AddOneMethodologyDraftIndex.cs`
- `tests/DnC.Api.Tests/AdminAndExpertTests.cs`
