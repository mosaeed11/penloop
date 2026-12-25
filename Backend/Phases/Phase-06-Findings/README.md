# Phase 6: الثغرات والأدلة

**الهدف:** كل ثغرة تتخزن بدليلها من غير أسرار، ونعرف نفس الثغرة في كل فحص.

**محتاجة قبلها:** Phase 4.

## الباك إند محتاج إيه

| Method | Endpoint | بيعمل إيه |
|---|---|---|
| GET | `/api/scans/{id}/findings` | Critical الأول، بفلاتر `severity` و`status` و`endpoint` |
| GET | `/api/findings/{id}` | التفاصيل والدليل المتغطي وخطوات الإصلاح |
| PATCH | `/api/findings/{id}` | تعليم false positive بسبب، وبس. بيتسجل في الـ audit |
| GET | `/api/findings/{id}/history` | ظهرت إمتى، واتصلحت إمتى، ورجعت إمتى |

## الداتابيز محتاجة إيه

| الجدول | فيه إيه |
|---|---|
| `findings` | صف واحد للثغرة في المشروع مهما اتكررت، بالبصمة `Fingerprint`، ومعاه حالة الـ false positive |
| `scan_findings` | ظهور الثغرة في فحص معين: الحالة، والخطورة، والدليل، والمصدر automated أو manual، ورأي الخبير |

السكريبت: [database.sql](database.sql)

## اللي اتنفذ بشكل مختلف عن الوثيقة، وليه

- الوثيقة فيها جدول `findings` واحد. اتقسم اتنين عشان تاريخ الثغرة يفضل محفوظ لكل فحص.
- الثغرة بتبقى Fixed بس لو الـ worker فحص مكانها تاني ومالقاهاش. لو ما وصلّوش، بتفضل مفتوحة.
- البصمة SHA-256 من الأصل والـ endpoint والـ parameter ورقم الاختبار، مش من العنوان.
- الأسرار بتتغطى قبل التخزين، فالدليل الخام مش موجود في الداتابيز أصلا.
- أي ثغرة على مكان برّه النطاق الموقّع بتترفض.

## فاضل

- قرار: نحتفظ بنسخة خام مشفرة من الدليل للخبير ولا لأ (TBD).

## ملفات المرحلة

كلها في [code](code/)، بنفس مساراتها في المشروع.

- `src/DnC.Api/Endpoints/FindingEndpoints.cs`
- `src/DnC.Application/Findings/FindingContracts.cs`
- `src/DnC.Domain/Findings/Evidence.cs`
- `src/DnC.Domain/Findings/EvidenceMasker.cs`
- `src/DnC.Domain/Findings/Finding.cs`
- `src/DnC.Domain/Findings/FindingEnums.cs`
- `src/DnC.Domain/Findings/FindingFingerprint.cs`
- `src/DnC.Domain/Findings/ScanFinding.cs`
- `src/DnC.Infrastructure/Findings/FindingService.cs`
- `tests/DnC.Api.Tests/FindingAndReportTests.cs`
- `tests/DnC.Domain.Tests/FindingRulesTests.cs`
