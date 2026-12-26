# Phase 1: التسجيل والدخول

**الهدف:** أي حد يعمل حساب ومعاه منظمته، ويدخل ويخرج بأمان، ويرجّع الباسورد لو نسيه.

**محتاجة قبلها:** مفيش، دي أول مرحلة.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST | `/api/v1/auth/register` | بيعمل المستخدم والمنظمة مع بعض في transaction واحدة، والمستخدم بيبقى owner، وبيتسجل رقم نسخة الشروط اللي وافق عليها. `legalVersion` اختياري: لو مش مبعوت بتتسجل النسخة المنشورة ساعتها |
| POST | `/api/v1/auth/login` | access token، أو `mfaRequired` ومعاه `mfaToken` لو الـ MFA شغال. كل محاولة بتتسجل، و5 محاولات غلط من نفس الإيميل والـ IP بيقفلوا 15 دقيقة |
| POST | `/api/v1/auth/login/mfa` | الخطوة التانية بكود التطبيق أو recovery code |
| POST | `/api/v1/auth/refresh` | access token جديد من الـ cookie، والـ refresh token بيتغير كل مرة |
| POST | `/api/v1/auth/logout` | بيقفل الجهاز الحالي بس |
| GET | `/api/v1/me` | المستخدم ومنظمته ودوره، عشان الفرونت يختار الواجهة |
| POST | `/api/v1/auth/forgot-password` | رابط صالح 30 دقيقة، والرد واحد سواء الإيميل موجود أو لأ |
| POST | `/api/v1/auth/reset-password` | باسورد جديد وخروج من كل الأجهزة |
| POST | `/api/v1/auth/verify-email` | تأكيد الإيميل من الرابط اللي بيوصل |
| GET | `/api/v1/legal/current` | نسخة الشروط الحالية عشان فورم التسجيل يعرضها |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `users` | الاسم والإيميل وhash الباسورد وحالة الـ MFA |
| `roles`، `user_roles`، `user_claims`، `role_claims`، `user_logins`، `user_tokens` | جداول ASP.NET Core Identity. سر الـ MFA في `user_tokens` |
| `organizations` | المنظمة |
| `org_members` | المستخدم ودوره في المنظمة: owner أو admin أو member. الحساب في منظمة واحدة بس |
| `user_sessions` | جلسة لكل جهاز، وفيها hash الـ refresh token |
| `used_refresh_tokens` | التوكنز القديمة، عشان لو واحد اتسرق واتبعت تاني الجلسة تتقفل |
| `login_attempts` | كل محاولة دخول ناجحة أو فاشلة |
| `legal_versions`، `user_legal_acceptances` | نسخ الشروط، ومين وافق على أنهي نسخة وإمتى |
| `data_protection_keys` | مفاتيح التوقيع، عشان روابط الـ reset تفضل شغالة بعد الـ restart |

السكريبت: [01-auth.sql](../../Database/SqlServer/01-auth.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- الوثيقة كاتبة Sanctum (Laravel). هنا JWT قصير ومعاه refresh token في cookie.
- مفيش جدول `password_reset_tokens`: التوكن موقّع من Identity ومش محتاج تخزين.
- الدور في `org_members` مش في `users`، والموافقة على الشروط في `user_legal_acceptances` مش عمود في `organizations`.

## فاضل

- اختيار مزوّد الإيميل (TBD). الكود جاهز لأي SMTP.

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Auth`
- القواعد والكيانات: `src/Penloop.Domain/Accounts`، و`src/Penloop.Domain/Organizations`
- التستات: `tests/Penloop.Api.Tests/AuthEndpointsTests.cs`، و`tests/Penloop.Api.Tests/AuthHardeningTests.cs`، و`tests/Penloop.Api.Tests/EmailDeliveryTests.cs`، و`tests/Penloop.Api.Tests/PlatformSetupTests.cs`
