# PenLoop — System Architecture & Team Guide

> **PenLoop** هي منصة **Continuous Authorized Web Penetration Testing** (اختبار اختراق مستمر ومصرّح به للمواقع)، مبنية من شاشات Stitch (`stitch_penloop_web_security_platform`) ونظام التصميم **Calm Security Architecture**.

---

## 1. الهيكل العام للمشروع (Monorepo Structure)

```text
Penloop/
├── ARCHITECTURE.md                         # هذا الملف: مرجع الفريق بالكامل
├── stitch_penloop_web_security_platform/   # مرجع الـ UI والـ DESIGN.md من Stitch
├── Mobile/                                 # تطبيق الموبايل (Flutter + Cubit - Feature-First)
├── Website/                                # تطبيق الويب (React JS - Feature-First)
└── Backend/                                # السيرفر (.NET Web API + MySQL)
```

---

## 2. تقسيم الفيتشرز (Features Map) بناءً على شاشات Stitch الـ 17

| # | اسم الفيتشر (`Feature`) | الشاشات المقابلة في Stitch | المسؤولية الأساسية |
|---|---|---|---|
| 1 | `landing` | `01_landing` / `continuous_authorized_penetration_testing` | صفحة الهبوط التعريفية (الويب والموبايل)، عرض Regression Monitor، وروابط التسجيل والباقات |
| 2 | `auth` | `02_sign_up_log_in` | إنشاء الحساب (الاسم، الإيميل، اسم المؤسسة، الباسورد)، تسجيل الدخول، JWT + Refresh Token |
| 3 | `websites` | `03_my_websites`, `04_add_website`, `05_verify_ownership`, `06_authorization_scope`, `13_website_details` | إدارة المواقع، إضافة دومين، التحقق من الملكية عبر DNS TXT، تحديد الـ Scope والتفويض، تفاصيل الموقع |
| 4 | `scans` | `07_start_test`, `08_test_in_progress`, `14_test_history` | بدء فحص أمني (مرة واحدة أو مجدول)، متابعة الفحص الحي، إيقاف الفحص، سجل الفحوصات السابقة |
| 5 | `findings` | `09_test_results`, `10_finding_details`, `11_compare_with_previous_test` | عرض نتائج الفحص، تفاصيل الثغرة والأدلة والـ Payload، طلب إعادة الفحص (`Request re-test`)، ومقارنة التغيرات (Regression / New / Still Open / Verified Clean) |
| 6 | `reports` | `12_report_preview` | معاينة التقرير (Technical Report & Executive Summary) وتصديره بصيغة PDF أو JSON |
| 7 | `expert_review` | `15_request_expert_review` | طلب مراجعة خبير بشري لـ Cycle معين مع كتابة الـ Escalation Brief |
| 8 | `account` | `16_account_security` | إعدادات البروفايل، المصادقة الثنائية (2FA) ورموز الاسترداد، الجلسات النشطة، وأعضاء المؤسسة والأدوار |
| 9 | `billing` | `17_plans_pricing` | عرض الباقات (Basic / Advanced / Expert Hybrid)، التبديل بين الشهري والسنوي، وإدارة الاشتراك |

> **قاعدة تصميمية هامة من `DESIGN.md`:**
> ممنوع وضع أي زر "Auto-fix" في أي شاشة. الإصلاح يتم بواسطة مهندسي العميل، والتحقق يتم عبر زر **`Request re-test`**.

---

## 3. توزيع العمل على الفريق بدون تعارض (Team Collaboration Rules)

1. **كل مطوّر يمسك Feature كاملة** (أو طبقة داخل Feature معينة):
   - في **Mobile (`Flutter + Cubit`)**: كل فيتشر مستقلة في `lib/features/<feature_name>/` وتحتوي على:
     - `data/` (Models + Repository/Remote DataSource)
     - `logic/` (Cubit + State)
     - `presentation/` (Pages + Widgets خاصة بالفيتشر فقط)
   - في **Website (`React JS`)**: كل فيتشر مستقلة في `src/features/<feature_name>/` وتحتوي على:
     - `data/` (API service functions)
     - `logic/` (Custom Hooks / State logic)
     - `presentation/` (Pages + Components خاصة بالفيتشر فقط)
   - في **Backend (`.NET + MySQL`)**: كل فيتشر مستقلة في `src/Penloop.Api/Features/<FeatureName>/` (Vertical Slice) وتحتوي على Controller + Service + DTOs + Validators.
2. **القاعدة الذهبية لتجنب الـ Merge Conflicts:**
   - لا تعدّل في `core/` أو `shared/` إلا بالاتفاق مع الفريق (أو في PR منفصل صغير).
   - أي Widget أو Component مستخدم في فيتشر واحدة فقط يوضع داخل `presentation/widgets/` (أو `components/`) الخاصة بتلك الفيتشر، وليس في `core/`.
   - الـ Routing والـ DI (Dependency Injection) مسجلين في ملفات مركزية واضحة (`app_router`, `injection_container`, `Program.cs`) بسطر واحد لكل فيتشر.

---

## 4. عقد الـ API الموحد بين Backend و (Mobile + Website)

كل الـ Endpoints تبدأ بـ `/api/v1/`:
- **Auth:** `POST /auth/register`, `POST /auth/login`, `POST /auth/refresh`, `POST /auth/logout`
- **Websites:** `GET /websites`, `POST /websites`, `GET /websites/{id}`, `POST /websites/{id}/verify-dns`, `PUT /websites/{id}/scope`
- **Scans:** `POST /websites/{id}/scans`, `GET /scans/{scanId}`, `POST /scans/{scanId}/cancel`, `GET /websites/{id}/scans`
- **Findings:** `GET /scans/{scanId}/findings`, `GET /findings/{findingId}`, `POST /findings/{findingId}/retest`, `GET /scans/{scanId}/compare`
- **Reports:** `GET /scans/{scanId}/report`, `GET /scans/{scanId}/report/pdf`, `GET /scans/{scanId}/report/json`
- **Expert Review:** `POST /scans/{scanId}/expert-review`, `GET /expert-reviews`
- **Account & Org:** `GET /account/profile`, `PUT /account/profile`, `POST /account/2fa/configure`, `GET /account/sessions`, `DELETE /account/sessions/{id}`, `GET /organization/members`, `POST /organization/members/invite`
- **Billing:** `GET /billing/plans`, `POST /billing/subscribe`
