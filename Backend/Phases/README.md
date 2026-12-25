# الباك إند والداتابيز، مرحلة مرحلة

المشروع متقسم على الـ 10 phases اللي في صفحة Notion. كل فولدر فيه:

- `README.md`: المرحلة محتاجة إيه في الباك إند وإيه في الداتابيز.
- `database.sql`: الجداول اللي المرحلة بتضيفها (لو بتضيف).
- `code/`: ملفات المرحلة.

| Phase | الموضوع | endpoints | جداول جديدة |
|---|---|---|---|
| [1](Phase-01-Auth/README.md) | التسجيل والدخول | 10 | 15 |
| [2](Phase-02-Projects/README.md) | لوحة العميل والمشاريع | 5 | 1 |
| [3](Phase-03-Domain-Authorization/README.md) | التحقق من الدومين والتصريح | 8 | 3 |
| [4](Phase-04-Scans-Workers/README.md) | بدء الفحص ومتابعة التقدم | 9 | 5 |
| [5](Phase-05-Scan-History/README.md) | سجل الفحوصات والنتايج | 2 | - |
| [6](Phase-06-Findings/README.md) | الثغرات والأدلة | 4 | 2 |
| [7](Phase-07-Compare-Reports/README.md) | المقارنة والتقرير | 3 | 1 |
| [8](Phase-08-Schedule-Expert-Account/README.md) | الجدولة وطلب الخبير والإشعارات والحساب | 15 | 5 |
| [9](Phase-09-Admin/README.md) | لوحة الأدمن | 10 | - |
| [10](Phase-10-Expert/README.md) | لوحة الخبير | 7 | - |

عمود الـ endpoints بيعدّ صفوف الجدول في ملف المرحلة، والصف ممكن يكون فيه أكتر من مسار.

[Shared](Shared/code/) فيه اللي كل المراحل بتستخدمه: ملفات المشاريع، و`Program.cs`، و`AppDbContext`، والإعدادات.

## التشغيل

الكود .NET 10 وSQL Server 2022. المراحل بتعتمد على بعض، فمفيش مرحلة بتشتغل لوحدها. لو نسخت محتوى كل فولدرات `code` فوق بعض في فولدر واحد، بيطلع المشروع كامل. من جوه `Backend/Phases`:

```powershell
$full = "$HOME\penloop-backend"
New-Item -ItemType Directory -Force $full | Out-Null
Get-ChildItem -Directory | ForEach-Object { Copy-Item "$($_.FullName)\code\*" $full -Recurse -Force }
```

المشروع كامل هيبقى في `penloop-backend` جوه فولدر المستخدم بتاعك. من جواه:

1. انسخ `.env.example` لملف `.env` وحط فيه باسورد قوي، وشغّل `docker compose up -d`.
2. حط الـ connection string ومفتاح الـ JWT في user-secrets:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Default" "Server=127.0.0.1,14333;Database=DivideAndConquer;User Id=sa;Password=<password>;TrustServerCertificate=True" --project src/DnC.Api
   dotnet user-secrets set "Jwt:SigningKey" "<random, 32+ characters>" --project src/DnC.Api
   ```

3. `dotnet ef database update --project src/DnC.Infrastructure --startup-project src/DnC.Api`
4. `dotnet run --project src/DnC.Api --launch-profile http`، وصفحة تجربة الـ API على `http://localhost:5129/scalar/v1`.

## ملاحظات للفرونت والموبايل

- المسارات هنا هي اللي شغالة فعلا، وهي مختلفة عن العقد اللي في `ARCHITECTURE.md`: مفيش `/v1`، والـ website اسمه project.
- الداتابيز SQL Server، مش MySQL زي ما مكتوب في `ARCHITECTURE.md`.
- الـ refresh token بيرجع في cookie اسمها `dnc_refresh` (HttpOnly وSecure)، مش في الـ JSON.
- الباقات والدفع مش معمولين في الكود.
