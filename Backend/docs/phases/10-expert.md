# Phase 10: لوحة الخبير

**الهدف:** الخبير يراجع الثغرات بإيده، ويضيف اللي الأتمتة ما شافتوش، ويطلّع التقرير النهائي.

**محتاجة قبلها:** Phase 6 و7 و8 و9.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/v1/expert/requests` | الطلبات المتعيّنة له بس |
| GET | `/api/v1/expert/requests/{id}` | الملف كله في مكان واحد. كل فتحة بتتسجل في الـ audit |
| POST | `/api/v1/expert/requests/{id}/validate` | confirmed أو false_positive، ومعاه ملاحظة |
| POST | `/api/v1/expert/requests/{id}/findings` | ثغرة يدوية بنفس شكل الآلية، و`source = manual` |
| POST | `/api/v1/expert/requests/{id}/fixed` | الخبير اتأكد بنفسه إنها اتصلحت |
| POST | `/api/v1/expert/requests/{id}/messages` | رسالة للعميل |
| POST | `/api/v1/expert/requests/{id}/report` | التقرير النهائي: الآلي واليدوي مع بعض، والطلب بيتقفل والعميل بيوصله إشعار |

## الداتابيز محتاجة إيه

مفيش جداول جديدة. رأي الخبير في `scan_findings` (`ValidationStatus` و`ValidatedBy` و`AddedByExpertId`) من Phase 6، والطلب في `expert_requests` من Phase 8، والتقرير في `reports` من Phase 7.

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- الثغرة اليدوية بتدخل المقارنة زي أي ثغرة تانية.

## فاضل

- المرفقات: الدليل بياخد روابط صور بس، مفيش رفع ملفات.

## مكان الكود

- الـ API: `src/Penloop.Api/Features/ExpertPanel`
- القواعد والكيانات: `src/Penloop.Domain/ExpertReviews`، و`src/Penloop.Domain/Findings`
- التستات: `tests/Penloop.Api.Tests/AdminAndExpertTests.cs`
