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
│   └── Penloop.Infrastructure/  الداتابيز والـ JWT والـ 2FA والإيميلات والـ DNS والفحص والتقارير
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

الإيميلات وقت التطوير مش بتتبعت، كل إيميل بيتكتب ملف في `src/Penloop.Api/App_Data/mail`، ومنه تاخد لينك الدعوة أو تغيير كلمة السر.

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

## الإيميلات

على السيرفر لازم القيم دي، ومن غيرها الـ API مش هيشتغل:

| القيمة | مثال |
|---|---|
| `Email:Host` و`Email:Port` | `smtp.example.com` و`587` |
| `Email:User` و`Email:Password` | بيانات الـ SMTP (سرية) |
| `Email:From` | `PenLoop <no-reply@example.com>` |
| `Email:WebsiteUrl` | عنوان الـ Website |

اللينكات اللي جوه الإيميلات محتاجة صفحتين في الـ Website. الرمز بييجي بعد `#token=`:

- `/reset-password` تبعت `POST /auth/reset-password` بـ `{ token, password }`.
- `/accept-invitation` تبعت `POST /auth/accept-invitation` بـ `{ token, fullName, password }`.

## الصلاحيات

| الدور | يقدر يعمل إيه |
|---|---|
| `owner` | كل حاجة، ومنها الباقة وتعيين الـ admins |
| `admin` | المواقع والنطاق والأعضاء، وكل اللي تحت |
| `security_engineer` | يبدأ ويلغي الفحص، ويطلب re-test، أو خبير لو الباقة Expert / Hybrid |
| `viewer` | قراءة بس |

### الخبير

الخبير حساب عادي بيتعلّم عليه من الداتابيز، ومفيش مسار يقدر يعمل كده:

```sql
UPDATE users SET is_expert = TRUE WHERE email = 'expert@example.com';
```

بيشوف كل طلبات المراجعة وتقرير الفحص اللي عليه طلب بس. باقي بيانات العملاء مقفولة عليه. `isExpert` بترجع مع بيانات المستخدم في الـ login.

## مسارات زيادة عن `ARCHITECTURE.md`

كل المسارات اللي في الاتفاق موجودة. دول اتضافوا عشان الشاشات محتاجاهم:

| المسار | ليه |
|---|---|
| `POST /auth/accept-invitation` | اللي اتعزم يعمل حسابه |
| `POST /auth/forgot-password` و`/auth/reset-password` | "Forgot password?" |
| `GET /expert-reviews/{id}` و`POST /expert-reviews/{id}/messages` | متابعة الطلب والرسايل مع الخبير |
| `GET /expert/reviews` و`GET /expert/reviews/{id}` | الطلبات عند الخبير، ومعاها التقرير والرسايل |
| `POST /expert/reviews/{id}/take` و`/messages` و`/complete` | الخبير يستلم الطلب، ويرد، ويقفله بالنتيجة |
| `DELETE /websites/{id}` | مسح موقع |
| `DELETE /websites/{id}/schedule` | إيقاف الفحص المتكرر |
| `POST /account/2fa/confirm` و`/disable` | تأكيد الـ 2FA وقفله |
| `DELETE /account/sessions` | "Revoke all other sessions" |
| `PATCH` و`DELETE /organization/members/{id}` | تغيير الدور وإزالة عضو |
| `DELETE /organization/invitations/{id}` | إلغاء دعوة |

## التعديلات على `schema.sql`

الجداول التسعة موجودة زي ما هي، واتضاف عليها جدول `expert_review_messages` والأعمدة دي:

| المكان | الإضافة |
|---|---|
| `users` | `two_factor_last_step` و`two_factor_recovery_codes` و`password_reset_token` و`password_reset_expires_at` و`is_expert` |
| `email` في `users` و`organization_invitations` | مقارنة بالحرف (`utf8mb4_bin`)، عشان `a` و`ä` مايبقوش نفس الإيميل |
| `user_sessions` و`organization_invitations` | العمود فيه SHA-256 للرمز، مش الرمز نفسه |
| `websites` | `scan_cadence` و`next_scan_at` للفحص المتكرر، ومنع تكرار نفس الدومين في المؤسسة |
| `security_scans` | `failure_reason`، ومنع فحصين مع بعض على نفس الموقع |
| `expert_reviews` | `assigned_to` للخبير، و`requested_by` بيبقى NULL لما العضو يخرج، بدل ما الطلب يتمسح |
| `expert_review_messages` | `created_at` بأجزاء الثانية (`DATETIME(6)`)، عشان رسالتين في نفس الثانية يفضلوا بترتيبهم |

## الفحص

`ScanEngineWorker` بياخد الفحوصات من الداتابيز بالدور، و`WebScanEngine` بينفذها. السيرفر بيشغل 3 فحوصات مع بعض لمواقع مختلفة، والرقم بيتغير من `ScanWorker:MaxParallelScans` (من 1 لـ 20). نفس الدومين بيتفحص مرة واحدة في نفس الوقت، حتى لو متسجل عند مؤسستين. قبل أي طلب بيتأكد إن الدومين متحقق منه، والتصريح ساري، والرابط جوه النطاق ومش في الاستثناءات.

الفحص بيبعت طلبات GET بس، وبيدور على:

- الـ security headers الناقصة، وخصائص الـ cookies، وظهور إصدار السيرفر.
- الموقع اللي بيرد على http من غير تحويل.
- في `standard` و`aggressive`: ملفات `/.env` و`/.git` المكشوفة، وإعدادات CORS.
- في `aggressive` بس: SQL injection و XSS في الـ parameters اللي في اللينكات وفورمات البحث. بيبعت علامة `'` واحدة وعلامة نص مالهاش ضرر، ويقارن الرد بالرد العادي.

الفحص مش بيبعت POST، ومش بيدخل على صفحات تسجيل الدخول، وبيسيب أي لينك فيه كلمة زي delete أو checkout أو save. ولو الموقع رد بخمس أخطاء سيرفر ورا بعض، بيقف.

المشكلة بتبقى `verified_clean` بس لو الفحص دور عليها تاني ومالقاهاش. مثال: فحص `passive` مش بيدور على `/.env`، فالمشكلة دي بتفضل `still_open` لحد فحص `standard`، أو لحد ما الملف يرجع 404.

اللي مش بيكشفه: SQL injection اللي مش بيظهر معاه خطأ، والـ XSS المتخزن، والصفحات اللي ورا تسجيل دخول.

## لسه ماتعملش

- **الدفع:** `POST /billing/subscribe` بيغير الباقة من غير ما ياخد فلوس. محتاج حساب على بوابة دفع، ولازم يتعمل قبل الإطلاق.
