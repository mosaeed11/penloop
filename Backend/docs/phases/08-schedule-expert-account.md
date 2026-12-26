# Phase 8: الجدولة وطلب الخبير والإشعارات والحساب

**الهدف:** الفحص يتكرر لوحده، والعميل يطلب خبير، وتوصله إشعارات، ويدير حسابه وأعضاء منظمته.

**محتاجة قبلها:** Phase 4 و6 و7.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| POST, GET | `/api/v1/websites/{id}/schedule` | فحص يومي أو أسبوعي أو شهري |
| PATCH, DELETE | `/api/v1/schedules/{id}` | تفعيل، وإيقاف، وتغيير الموعد، ومسح |
| POST | `/api/v1/scans/{id}/expert-review` | طلب خبير لفحص خلص، ومعاه نسخة ثابتة من النطاق والثغرات والأدلة |
| GET | `/api/v1/expert-reviews?websiteId=`، `/api/v1/expert-reviews/{id}` | طلبات المنظمة أو موقع واحد، وحالة الطلب ورسايله |
| POST | `/api/v1/expert-reviews/{id}/messages`، `/cancel` | رسالة للخبير، أو إلغاء قبل ما يبدأ |
| GET | `/api/v1/notifications` | إشعارات المستخدم وعدد اللي ما اتقرتش |
| PATCH, POST | `/api/v1/notifications/{id}/read`، `/read-all` | تعليم كمقروء |
| GET, PUT | `/api/v1/account/profile` | بيانات الحساب وتعديلها |
| POST | `/api/v1/account/password` | تغيير الباسورد وخروج من باقي الأجهزة |
| POST | `/api/v1/account/2fa/configure`، `/confirm`، `/recovery-codes`، `/disable` | الـ MFA بيتفعّل بعد تأكيد أول كود |
| POST | `/api/v1/account/email/confirmation` | إرسال رابط تأكيد الإيميل تاني |
| GET, DELETE | `/api/v1/account/sessions` | الأجهزة المفتوحة، وإنهاء أي جهاز |
| GET, PATCH, DELETE | `/api/v1/organization/members` | أعضاء المنظمة وأدوارهم |
| POST | `/api/v1/organization/members/invite` | دعوة بالإيميل صالحة 7 أيام |
| GET, DELETE | `/api/v1/organization/invitations` | الدعوات اللي لسه ما اتقبلتش، وإلغاء دعوة |
| POST | `/api/v1/invitations/preview`، `/accept`، `/join` | اللي وصلته الدعوة يشوفها، ويقبلها بحساب جديد أو بحسابه |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `schedules` | جدول واحد لكل مشروع: التكرار، والموعد الجاي، ونتيجة آخر تشغيل |
| `expert_requests` | طلب الخبير، والخبير المتعيّن، والنسخة الثابتة `AssessmentPackageJson` |
| `expert_request_messages` | الرسايل بين العميل والخبير |
| `notifications` | إشعارات كل مستخدم |
| `org_invitations` | الدعوات، والرابط متخزن hash |

السكريبت: [08-schedule-expert-account.sql](../../Database/SqlServer/08-schedule-expert-account.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- كل تشغيل تلقائي بيعدي على نفس فحوصات زرار البدء. لو التصريح انتهى، بيتسجل Skipped والسبب.
- `WAITING_FOR_HUMAN_REVIEW` مش حالة متخزنة: بتتحسب من وجود طلب مفتوح وبترجع في `waitingForHumanReview`.
- الرسايل والدعوات ليهم جداول، والوثيقة ما كتبتش جداولهم.

## فاضل

- الإشعارات بالإيميل، وظهورها لحظيا (TBD).

## مكان الكود

- الـ API: `src/Penloop.Api/Features/Scans` (`Schedule*`)، و`src/Penloop.Api/Features/ExpertReview`، و`src/Penloop.Api/Features/Notifications`، و`src/Penloop.Api/Features/Account`
- القواعد والكيانات: `src/Penloop.Domain/Schedules`، و`src/Penloop.Domain/ExpertReviews`، و`src/Penloop.Domain/Notifications`، و`src/Penloop.Domain/Organizations`
- التستات: `tests/Penloop.Api.Tests/WorkflowTests.cs`، و`tests/Penloop.Api.Tests/OrganizationTests.cs`
