# PenLoop Backend

ASP.NET Core على .NET 10، وEF Core، وSQL Server 2022.

مشروع واحد بيتفتح من `Penloop.slnx`، ومتقسم features زي ما متفقين في `ARCHITECTURE.md`: كل feature في فولدر واحد جوه `src/Penloop.Api/Features`.

```
Backend/
├── Penloop.slnx
├── src/
│   ├── Penloop.Api/
│   │   ├── Program.cs          سطر واحد لكل feature
│   │   ├── Common/             اللي كل الـ features بتستخدمه
│   │   └── Features/<Name>/    الـ endpoints والـ service والـ DTOs والـ validators
│   ├── Penloop.Domain/         الكيانات وقواعد الشغل، من غير داتابيز ولا HTTP
│   └── Penloop.Infrastructure/ AppDbContext والـ migrations والإيميل والـ background jobs
├── tests/
├── tools/Penloop.FakeWorker/   worker تجريبي بنتايج مختلقة
├── Database/SqlServer/         سكريبت الجداول لكل مرحلة، للقراءة
└── docs/phases/                شرح كل مرحلة من مراحل Notion
```

## الـ Features

| الفولدر | فيه إيه | المراحل |
|---|---|---|
| `Auth` | التسجيل والدخول والـ tokens وتأكيد الإيميل | [1](docs/phases/01-auth.md) |
| `Websites` | المواقع (اسمها projects في الـ API)، والتحقق من الدومين، والتصريح | [2](docs/phases/02-projects.md)، [3](docs/phases/03-domain-authorization.md) |
| `Scans` | بدء الفحص ومتابعته وسجله، والجدولة | [4](docs/phases/04-scans-workers.md)، [5](docs/phases/05-scan-history.md)، [8](docs/phases/08-schedule-expert-account.md) |
| `Workers` | الـ API اللي الـ workers بتكلمه، على `/internal` | [4](docs/phases/04-scans-workers.md) |
| `Findings` | الثغرات، ومقارنة فحصين | [6](docs/phases/06-findings.md)، [7](docs/phases/07-compare-reports.md) |
| `Reports` | تقرير الـ PDF | [7](docs/phases/07-compare-reports.md) |
| `ExpertReview` | طلب مراجعة خبير، من ناحية العميل | [8](docs/phases/08-schedule-expert-account.md) |
| `Notifications` | الإشعارات | [8](docs/phases/08-schedule-expert-account.md) |
| `Account` | البروفايل والـ 2FA والجلسات، وأعضاء المؤسسة | [8](docs/phases/08-schedule-expert-account.md) |
| `Admin` | لوحة الأدمن، وأوامر تجهيز سيرفر جديد | [9](docs/phases/09-admin.md) |
| `ExpertPanel` | لوحة الخبير | [10](docs/phases/10-expert.md) |
| `Billing` | لسه ماتعملش، الملفات فيها وصف المطلوب بس | - |

جوه كل feature:

- `<X>Endpoints.cs`: المسارات والصلاحيات (بدل الـ Controller).
- `<X>Contracts.cs`: الـ DTOs والـ validators والـ interface.
- `<X>Service.cs`: الشغل نفسه.
- `<Name>Feature.cs`: تسجيل الـ services والمسارات، و`Program.cs` بينادي عليه.

لو هتضيف feature: فولدر جديد جوه `Features`، وسطرين في `Program.cs` (`AddXFeature` و`MapXFeature`).

## التشغيل

محتاج .NET SDK 10 وDocker وأداة EF (`dotnet tool install --global dotnet-ef --version "10.*"`). الأوامر من جوه `Backend`:

1. انسخ `.env.example` لملف `.env` وحط فيه باسورد قوي، وبعدها:

   ```powershell
   docker compose up -d
   ```

2. الـ connection string ومفتاح الـ JWT في user-secrets، مش في `appsettings.json`:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Default" "Server=127.0.0.1,14333;Database=PenLoop;User Id=sa;Password=<password>;TrustServerCertificate=True" --project src/Penloop.Api
   dotnet user-secrets set "Jwt:SigningKey" "<random, 32+ characters>" --project src/Penloop.Api
   ```

3. اعمل الجداول وشغّل:

   ```powershell
   dotnet ef database update --project src/Penloop.Infrastructure --startup-project src/Penloop.Api
   dotnet run --project src/Penloop.Api --launch-profile http
   ```

صفحة تجربة الـ API: `http://localhost:5129/scalar/v1`.

التستات بـ `dotnet test Penloop.slnx`، وبتشتغل على داتابيز لوحدها اسمها `PenLoop_Tests` على نفس السيرفر.

## الداتابيز

الجداول بتتعمل من الـ migrations اللي في `src/Penloop.Infrastructure/Persistence/Migrations`. الملفات اللي في `Database/SqlServer` بتوضح كل مرحلة ضافت إيه.

`Database/schema.sql` هو التصور الأول بـ MySQL، والكود مش بيستخدمه.

## أهم الاختلافات عن `ARCHITECTURE.md`، ومحتاجة قرار من التيم

| الموضوع | المكتوب | الموجود في الكود |
|---|---|---|
| الداتابيز | MySQL | SQL Server |
| إعادة فحص ثغرة | `/findings/{id}/retest` | مش موجود، بيتعمل فحص جديد للموقع |
| التقرير | `/report` و`/report/pdf` و`/report/json` | `/report/pdf` بس |
| الباقات | `/billing` | مش موجودة |

باقي المسارات زي المكتوب في `ARCHITECTURE.md`، و`ContractTests` بيتأكد منها. اسم المشروع في الـ JSON لسه `projectId`.

## للفرونت والموبايل

شغّل الـ API، وبعدها في `Website/.env.local` اكتب السطر ده وشغّل الموقع على port 5173:

```
VITE_API_URL=http://localhost:5129/api/v1
```

كل رد فيه خطأ معاه `message`، جملة واحدة جاهزة للعرض للمستخدم.

الـ refresh token بيرجع في cookie اسمها `dnc_refresh` (HttpOnly وSecure)، مش في الـ JSON.
