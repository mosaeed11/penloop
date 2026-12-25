# Phase 8: الجدولة وطلب الخبير والإشعارات والحساب

**الهدف:** الفحص يتكرر لوحده، والعميل يطلب خبير، وتوصله إشعارات، ويدير حسابه وأعضاء منظمته.

**محتاجة قبلها:** Phase 4 و6 و7.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST, GET | `/api/projects/{id}/schedule` | فحص يومي أو أسبوعي أو شهري |
| PATCH, DELETE | `/api/schedules/{id}` | تفعيل، وإيقاف، وتغيير الموعد، ومسح |
| POST | `/api/projects/{id}/expert-review` | طلب خبير لفحص خلص، ومعاه نسخة ثابتة من النطاق والثغرات والأدلة |
| GET | `/api/projects/{id}/expert-reviews`، `/api/expert-reviews/{id}` | الطلبات، وحالة الطلب ورسايله |
| POST | `/api/expert-reviews/{id}/messages`، `/cancel` | رسالة للخبير، أو إلغاء قبل ما يبدأ |
| GET | `/api/notifications` | إشعارات المستخدم وعدد اللي ما اتقرتش |
| PATCH, POST | `/api/notifications/{id}/read`، `/read-all` | تعليم كمقروء |
| GET, PATCH | `/api/account` | بيانات الحساب وتعديلها |
| POST | `/api/account/password` | تغيير الباسورد وخروج من باقي الأجهزة |
| POST | `/api/account/mfa/enable`، `/confirm`، `/recovery-codes`، `/disable` | الـ MFA بيتفعّل بعد تأكيد أول كود |
| POST | `/api/account/email/confirmation` | إرسال رابط تأكيد الإيميل تاني |
| GET, DELETE | `/api/account/sessions` | الأجهزة المفتوحة، وإنهاء أي جهاز |
| GET, PATCH, DELETE | `/api/organization/members` | أعضاء المنظمة وأدوارهم |
| GET, POST, DELETE | `/api/organization/invitations` | دعوة بالإيميل صالحة 7 أيام |
| POST | `/api/invitations/preview`، `/accept`، `/join` | اللي وصلته الدعوة يشوفها، ويقبلها بحساب جديد أو بحسابه |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `schedules` | جدول واحد لكل مشروع: التكرار، والموعد الجاي، ونتيجة آخر تشغيل |
| `expert_requests` | طلب الخبير، والخبير المتعيّن، والنسخة الثابتة `AssessmentPackageJson` |
| `expert_request_messages` | الرسايل بين العميل والخبير |
| `notifications` | إشعارات كل مستخدم |
| `org_invitations` | الدعوات، والرابط متخزن hash |

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- كل تشغيل تلقائي بيعدي على نفس فحوصات زرار البدء. لو التصريح انتهى، بيتسجل Skipped والسبب.
- `WAITING_FOR_HUMAN_REVIEW` مش حالة متخزنة: بتتحسب من وجود طلب مفتوح وبترجع في `waitingForHumanReview`.
- الرسايل والدعوات ليهم جداول، والوثيقة ما كتبتش جداولهم.

## فاضل

- الإشعارات بالإيميل، وظهورها لحظيا (TBD).

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/OrganizationEndpoints.cs`
- `src/DnC.Api/Endpoints/WorkflowEndpoints.cs`
- `src/DnC.Application/Organizations/OrganizationContracts.cs`
- `src/DnC.Application/Workflow/WorkflowContracts.cs`
- `src/DnC.Domain/ExpertReviews/ExpertRequest.cs`
- `src/DnC.Domain/ExpertReviews/ExpertRequestMessage.cs`
- `src/DnC.Domain/Notifications/Notification.cs`
- `src/DnC.Domain/Organizations/OrgInvitation.cs`
- `src/DnC.Domain/Schedules/Schedule.cs`
- `src/DnC.Infrastructure/Organizations/OrganizationService.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/OrgInvitationConfiguration.cs`
- `src/DnC.Infrastructure/Persistence/Configurations/WorkflowConfigurations.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221221330_AddSchedulesExpertReviewsAndNotifications.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221224632_AddOrganizationInvitations.cs`
- `src/DnC.Infrastructure/Persistence/Migrations/20261221230633_AddScheduleAnchorDay.cs`
- `src/DnC.Infrastructure/Workflow/AccountService.cs`
- `src/DnC.Infrastructure/Workflow/EmailVerificationService.cs`
- `src/DnC.Infrastructure/Workflow/ExpertReviewService.cs`
- `src/DnC.Infrastructure/Workflow/NotificationService.cs`
- `src/DnC.Infrastructure/Workflow/ScheduleService.cs`
- `src/DnC.Infrastructure/Workflow/UserNotifier.cs`
- `tests/DnC.Api.Tests/OrganizationTests.cs`
- `tests/DnC.Api.Tests/WorkflowTests.cs`
- `tests/DnC.Domain.Tests/WorkflowRulesTests.cs`
