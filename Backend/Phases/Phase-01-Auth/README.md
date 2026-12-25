# Phase 1: التسجيل والدخول

**الهدف:** أي حد يعمل حساب ومعاه منظمته، ويدخل ويخرج بأمان، ويرجّع الباسورد لو نسيه.

**محتاجة قبلها:** مفيش، دي أول مرحلة.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST | `/api/register` | بيعمل المستخدم والمنظمة مع بعض في transaction واحدة، والمستخدم بيبقى owner، وبيتسجل رقم نسخة الشروط اللي وافق عليها |
| POST | `/api/login` | access token، أو `mfaRequired` ومعاه `mfaToken` لو الـ MFA شغال. كل محاولة بتتسجل، و5 محاولات غلط من نفس الإيميل والـ IP بيقفلوا 15 دقيقة |
| POST | `/api/login/mfa` | الخطوة التانية بكود التطبيق أو recovery code |
| POST | `/api/refresh` | access token جديد من الـ cookie، والـ refresh token بيتغير كل مرة |
| POST | `/api/logout` | بيقفل الجهاز الحالي بس |
| GET | `/api/me` | المستخدم ومنظمته ودوره، عشان الفرونت يختار الواجهة |
| POST | `/api/forgot-password` | رابط صالح 30 دقيقة، والرد واحد سواء الإيميل موجود أو لأ |
| POST | `/api/reset-password` | باسورد جديد وخروج من كل الأجهزة |
| POST | `/api/verify-email` | تأكيد الإيميل من الرابط اللي بيوصل |
| GET | `/api/legal/current` | نسخة الشروط اللي فورم التسجيل يبعتها |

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

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- الوثيقة كاتبة Sanctum (Laravel). هنا JWT قصير ومعاه refresh token في cookie.
- مفيش جدول `password_reset_tokens`: التوكن موقّع من Identity ومش محتاج تخزين.
- الدور في `org_members` مش في `users`، والموافقة على الشروط في `user_legal_acceptances` مش عمود في `organizations`.

## فاضل

- اختيار مزوّد الإيميل (TBD). الكود جاهز لأي SMTP.

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Common/SetupCommands.cs`
- `src/DnC.Api/Endpoints/AuthEndpoints.cs`
- `src/DnC.Application/Auth/AuthContracts.cs`
- `src/DnC.Application/Auth/AuthValidators.cs`
- `src/DnC.Application/Auth/IAuthService.cs`
- `src/DnC.Domain/Accounts/LegalVersion.cs`
- `src/DnC.Domain/Accounts/LoginAttempt.cs`
- `src/DnC.Domain/Accounts/UsedRefreshToken.cs`
- `src/DnC.Domain/Accounts/UserLegalAcceptance.cs`
- `src/DnC.Domain/Accounts/UserSession.cs`
- `src/DnC.Domain/Organizations/Organization.cs`
- `src/DnC.Domain/Organizations/OrgMember.cs`
- `src/DnC.Domain/Organizations/OrgRole.cs`
- `src/DnC.Infrastructure/Auth/AuthOptions.cs`
- `src/DnC.Infrastructure/Auth/AuthService.cs`
- `src/DnC.Infrastructure/Auth/MfaLoginTokens.cs`
- `src/DnC.Infrastructure/Auth/SignInCleanup.cs`
- `src/DnC.Infrastructure/Auth/TokenService.cs`
- `src/DnC.Infrastructure/Email/EmailQueue.cs`
- `src/DnC.Infrastructure/Email/LoggingEmailSender.cs`
- `src/DnC.Infrastructure/Email/NotConfiguredEmailSender.cs`
- `src/DnC.Infrastructure/Email/SmtpOptions.cs`
- `src/DnC.Infrastructure/Email/SmtpTransport.cs`
- `src/DnC.Infrastructure/Identity/ApplicationRole.cs`
- `src/DnC.Infrastructure/Identity/ApplicationUser.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/AccountConfigurations.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/ApplicationUserConfiguration.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/OrganizationConfiguration.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221183155_InitialIdentity.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221193541_AddRefreshTokenReuseDetection.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221194854_AddDataProtectionKeys.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261222080038_OneOrganizationPerAccount.cs`
- `src/DnC.Infrastructure/Persistence/SessionRevocationInterceptor.cs`
- `src/DnC.Infrastructure/Setup/PlatformSetup.cs`
- `tests/DnC.Api.Tests/AuthEndpointsTests.cs`
- `tests/DnC.Api.Tests/AuthHardeningTests.cs`
- `tests/DnC.Api.Tests/EmailDeliveryTests.cs`
- `tests/DnC.Api.Tests/PlatformSetupTests.cs`
