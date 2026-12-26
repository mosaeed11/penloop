# Phase 3: التحقق من الدومين والتصريح

**الهدف:** نثبت إن العميل صاحب الدومين، ونحفظ تصريح موقّع بالنطاق قبل أي فحص.

**محتاجة قبلها:** Phase 2.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST | `/api/projects/{id}/verify-domain` | بيطلّع TXT record فريد للمشروع |
| GET | `/api/projects/{id}/verify-domain` | الـ record المطلوب إضافته |
| POST | `/api/projects/{id}/verify-domain/check` | DNS lookup حقيقي، والرد فيه السبب لو فشل. كل محاولة في الـ audit |
| PUT | `/api/projects/{id}/domain` | تغيير الدومين: بيرجع unverified والتصريح بيتلغي |
| POST | `/api/projects/{id}/authorization` | توقيع التصريح: النطاق، والنوع Basic أو Advanced، وقواعد الاشتباك، وتاريخ الانتهاء |
| GET | `/api/projects/{id}/authorization` | التصريح الساري، أو null |
| GET | `/api/projects/{id}/authorizations` | كل التصاريح القديمة |
| DELETE | `/api/projects/{id}/authorization` | سحب التصريح، والفحص الشغال بيقف |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `domains` | دومين واحد لكل مشروع: الحالة، والتوكن، وآخر محاولة تحقق ونتيجتها |
| `authorizations` | التصريح الموقّع: النطاق JSON، ومين وافق وإمتى ومن أنهي IP. مابيتعدلش، بيتلغي بس |
| `audit_logs` | سجل الأحداث. ledger table، فـ SQL Server نفسه بيرفض أي تعديل أو مسح |

السكريبت: [03-domain-authorization.sql](../../Database/SqlServer/03-domain-authorization.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- تغيير النطاق = تصريح جديد بيلغي القديم. الداتابيز بتضمن تصريح ساري واحد لكل مشروع.
- الـ record اسمه `_dnc-verify` وقيمته بتبدأ بـ `dnc-verify=`، والوثيقة كاتبة `penloop-verify`. بيتغير من `appsettings.json` من غير كود.

## فاضل

- إعادة التحقق من الدومين كل فترة: التحقق بيحصل مرة واحدة دلوقتي.

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Websites` (`Domain*` و`ScanAuthorizationService.cs`)
- القواعد والكيانات: `src/Penloop.Domain/Projects`، و`src/Penloop.Domain/Authorizations`، و`src/Penloop.Domain/Audit`
- التستات: `tests/Penloop.Api.Tests/DomainAndAuthorizationTests.cs`
