# PenLoop Backend

ASP.NET Core Web API على ‎.NET 8 وMySQL 8.4، بنفس التقسيم المتفق عليه في `ARCHITECTURE.md`.

```text
Backend/
├── Database/schema.sql          الجداول. أي عمود جديد يتضاف هنا الأول
├── docker-compose.yml           MySQL على جهازك
├── src/
│   ├── Penloop.Api/
│   │   ├── Common/              اللي كل الـ features بتستخدمه (ApiResponse والأخطاء والصلاحيات)
│   │   └── Features/<Name>/     Controller + Service + DTOs
│   ├── Penloop.Domain/          الكيانات والـ enums وقواعد الشغل، من غير داتابيز ولا HTTP
│   └── Penloop.Infrastructure/  الداتابيز والـ JWT والـ 2FA والـ DNS والفحص والتقارير
└── tests/Penloop.Api.Tests/
```

## التشغيل

محتاج ‎.NET SDK 8 أو أحدث، وDocker. الأوامر من جوه `Backend`.

1. انسخ `.env.example` لملف `.env` وحط فيه باسورد، وبعدها:

   ```powershell
   docker compose up -d
   ```

   الجداول بتتعمل لوحدها أول مرة. لو `schema.sql` اتغير بعد كده، امسح الداتابيز المحلية بـ `docker compose down -v` وشغّل تاني (بيمسح البيانات اللي على جهازك).

2. القيم السرية بتتحط في user-secrets، مش في `appsettings.json`. حط الباسورد بتاعك مكان `YOUR_PASSWORD`:

   ```powershell
   cd src/Penloop.Api
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=127.0.0.1;Port=3306;Database=penloop_db;User=root;Password=YOUR_PASSWORD"
   dotnet user-secrets set "Jwt:SecretKey" ([Convert]::ToBase64String((1..48 | % { Get-Random -Max 256 })))
   dotnet user-secrets set "Encryption:Key" ([Convert]::ToBase64String((1..32 | % { Get-Random -Max 256 })))
   dotnet run
   ```

   المفاتيح دي للتطوير بس. على السيرفر اعمل مفاتيح جديدة بـ `openssl rand -base64 32`.

3. افتح <http://localhost:5080/swagger>.

الاختبارات محتاجة Docker شغال، وبتعمل MySQL مؤقتة لوحدها:

```powershell
dotnet test
```

## الرد

كل رد JSON له نفس الشكل:

```json
{ "success": true, "data": { }, "message": null, "errors": null }
```

- `message` جملة تنفع تتعرض للمستخدم زي ما هي.
- `errors` بتيجي مع 400 بس: اسم الحقل ورسايله.
- القيم الثابتة بتتكتب زي الداتابيز: `still_open` و`security_engineer` و`one_time`.

## تسجيل الدخول

- الـ access token مدته 30 دقيقة، ويتبعت في `Authorization: Bearer`.
- **Website:** الـ refresh token في cookie من نوع HttpOnly. ابعت الطلبات بـ `withCredentials: true`، ونادي `POST /auth/refresh` من غير body.
- **Mobile:** ابعت header اسمه `X-Client: mobile`، والـ refresh token هيرجع في الـ body. ابعته في `{ "refreshToken": "..." }` مع `/auth/refresh` و`/auth/logout`.
- كل refresh token بيشتغل مرة واحدة، فاحفظ الجديد اللي بيرجع.
- لو `twoFactorRequired` رجعت `true`، ابعت نفس طلب الـ login تاني ومعاه `twoFactorCode`.

## الصلاحيات

| الدور | يقدر يعمل إيه |
|---|---|
| `owner` | كل حاجة، ومنها الباقة وتعيين الـ admins |
| `admin` | المواقع والنطاق والأعضاء، وكل اللي تحت |
| `security_engineer` | يبدأ ويلغي الفحص، ويطلب re-test أو خبير |
| `viewer` | قراءة بس |

## مسارات زيادة عن `ARCHITECTURE.md`

كل المسارات اللي في الاتفاق موجودة. دول اتضافوا عشان الشاشات محتاجاهم:

| المسار | ليه |
|---|---|
| `POST /auth/accept-invitation` | اللي اتعزم يعمل حسابه |
| `DELETE /websites/{id}` | مسح موقع |
| `DELETE /websites/{id}/schedule` | إيقاف الفحص المتكرر |
| `POST /account/2fa/confirm` و`/disable` | تأكيد الـ 2FA وقفله |
| `DELETE /account/sessions` | "Revoke all other sessions" |
| `PATCH` و`DELETE /organization/members/{id}` | تغيير الدور وإزالة عضو |
| `DELETE /organization/invitations/{id}` | إلغاء دعوة |

## التعديلات على `schema.sql`

الجداول التسعة زي ما هي، واتضاف عليها:

| المكان | الإضافة |
|---|---|
| `users` | `two_factor_last_step` و`two_factor_recovery_codes` |
| `user_sessions` و`organization_invitations` | العمود فيه SHA-256 للرمز، مش الرمز نفسه |
| `websites` | `scan_cadence` و`next_scan_at` للفحص المتكرر، ومنع تكرار نفس الدومين في المؤسسة |
| `security_scans` | `failure_reason`، ومنع فحصين مع بعض على نفس الموقع |
| `expert_reviews` | `requested_by` بيبقى NULL لما العضو يخرج، بدل ما الطلب يتمسح |

## الفحص

`ScanEngineWorker` بياخد الفحوصات من الداتابيز واحد واحد، و`WebScanEngine` بينفذها. قبل أي طلب بيتأكد إن الدومين متحقق منه، والتصريح ساري، والرابط جوه النطاق ومش في الاستثناءات.

الفحص بيبعت طلبات GET عادية بس، وبيدور على:

- الـ security headers الناقصة، وخصائص الـ cookies، وظهور إصدار السيرفر.
- الموقع اللي بيرد على http من غير تحويل.
- في `standard` و`aggressive`: ملفات `/.env` و`/.git` المكشوفة، وإعدادات CORS.

`aggressive` بيعمل نفس فحوصات `standard` على صفحات أكتر وأسرع. مفيش فحص بـ payloads (زي SQL injection أو XSS) لسه.

## لسه ماتعملش

- **الدفع:** `POST /billing/subscribe` بيغير الباقة من غير ما ياخد فلوس. لازم يتربط ببوابة دفع قبل الإطلاق.
- **الإيميلات:** رمز الدعوة بيرجع في الرد للي عزم، ومفيش "نسيت كلمة السر".
- **شاشة الخبير:** العميل بيبعت الطلب ويتابعه، ومفيش مسار للخبير نفسه يرد منه.
