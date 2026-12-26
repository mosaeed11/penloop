# Phase 9: لوحة الأدمن

**الهدف:** فريق المنصة يراقب الـ workers والفحوصات، ويدير المستخدمين والمنهجية وطلبات الخبراء.

**محتاجة قبلها:** Phase 4 و8.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/v1/admin/overview` | أرقام عامة: الـ workers والطابور والفحوصات الفاشلة |
| GET, POST | `/api/v1/admin/workers` | الـ workers وحالتهم، وتسجيل worker جديد (المفتاح بيظهر مرة واحدة) |
| GET | `/api/v1/admin/workers/{id}` | استهلاكه، وآخر فحوصاته، وآخر أوامره |
| POST | `/api/v1/admin/workers/{id}/actions` | أوامر من قايمة ثابتة بس: stop_scan وrestart_worker وdisable_worker وenable_worker |
| POST | `/api/v1/admin/workers/{id}/rotate-key` | مفتاح جديد، والقديم بيقف فورا |
| GET | `/api/v1/admin/scans` | فحوصات كل المنظمات |
| GET, PATCH | `/api/v1/admin/users` | المستخدمين، وتغيير الدور، والإيقاف |
| GET, POST, PATCH, DELETE | `/api/v1/admin/methodology` | نسخ المنهجية واختباراتها، والنشر. المنشور مابيتعدلش |
| GET, POST | `/api/v1/admin/expert-requests`، `/{id}/assign` | الطلبات، وتعيين خبير وإشعاره |
| GET | `/api/v1/admin/audit` | سجل الأحداث، قراءة بس |

## الداتابيز محتاجة إيه

مفيش جداول جديدة هنا. `workers` و`methodology_versions` و`methodology_tests` اتعملوا في Phase 4 لأن الفحص محتاجهم. المرحلة بتضيف index واحد بس، بيضمن مسودة منهجية واحدة في نفس الوقت.

السكريبت: [09-admin.sql](../../Database/SqlServer/09-admin.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- كل المسارات محتاجة دور الأدمن، وكل أمر وتعديل بيتسجل في `audit_logs`.
- لما تنزل منهجية أحدث، المشروع بيرجّع `needsReassessment`، والتصريح الحالي بيفضل زي ما هو.
- أول أدمن بيتعمل من command line على السيرفر، مفيش endpoint لده.

## فاضل

- logs الـ worker نفسها مش بتظهر، بس استهلاكه وأوامره.
- محتوى المنهجية الحقيقي (TBD).

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Admin`
- القواعد والكيانات: `src/Penloop.Domain/Methodology`، و`src/Penloop.Domain/Workers`، و`src/Penloop.Domain/Audit`
- التستات: `tests/Penloop.Api.Tests/AdminAndExpertTests.cs`
