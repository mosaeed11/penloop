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

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- تغيير النطاق = تصريح جديد بيلغي القديم. الداتابيز بتضمن تصريح ساري واحد لكل مشروع.
- الـ record اسمه `_dnc-verify` وقيمته بتبدأ بـ `dnc-verify=`، والوثيقة كاتبة `penloop-verify`. بيتغير من `appsettings.json` من غير كود.

## فاضل

- إعادة التحقق من الدومين كل فترة: التحقق بيحصل مرة واحدة دلوقتي.

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/DomainEndpoints.cs`
- `src/DnC.Application/Domains/DomainContracts.cs`
- `src/DnC.Domain/Audit/AuditLog.cs`
- `src/DnC.Domain/Authorizations/ScanAuthorization.cs`
- `src/DnC.Domain/Authorizations/ScopeRules.cs`
- `src/DnC.Domain/Projects/Hostname.cs`
- `src/DnC.Domain/Projects/ProjectDomain.cs`
- `src/DnC.Infrastructure/Audit/AuditTrail.cs`
- `src/DnC.Infrastructure/Domains/DnsClientTxtLookup.cs`
- `src/DnC.Infrastructure/Domains/DomainVerificationOptions.cs`
- `src/DnC.Infrastructure/Domains/DomainVerificationService.cs`
- `src/DnC.Infrastructure/Domains/ScanAuthorizationService.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/AuthorizationAndAuditConfigurations.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221214730_AddDomainVerificationAndAuthorization.cs`
- `tests/DnC.Api.Tests/DomainAndAuthorizationTests.cs`
- `tests/DnC.Domain.Tests/DomainAndScopeTests.cs`
