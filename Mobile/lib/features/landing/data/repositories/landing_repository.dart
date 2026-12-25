// ==============================================================================
// Feature: landing | Layer: data
// الملف: repositories/landing_repository.dart
//
// مستودع بيانات صفحة الهبوط: يوفّر بيانات معاينة Regression Monitor التي
// تُعرض في شاشة 01 Landing. البيانات الحالية هي محتوى العرض التوضيحي الثابت
// المأخوذ من Stitch reference (penloop_mobile_01_landing/code.html)، إلى أن
// يُربط الـ endpoint الحقيقي من الـ Backend.
// ==============================================================================
import '../models/regression_preview_model.dart';

class LandingRepository {
  const LandingRepository();

  /// جلب بيانات معاينة Regression Monitor لشاشة الهبوط.
  Future<RegressionMonitorPreview> fetchRegressionPreview() async {
    return const RegressionMonitorPreview(
      domain: 'api.production-scope.net',
      targetBadge: 'Weekly Target',
      cycleSummary: 'Cycle: #14 Completed',
      monitorLabel: 'Regression Monitor Active',
      findings: [
        RegressionFindingPreview(
          severityLabel: 'Critical',
          severityKind: 'critical',
          code: 'CVE-2024-3400',
          title: 'Stateful Session Injection',
          description:
              'Token deserialization bypassed during automated refresh sequence.',
          statusLabel: 'Remediated v2.3.1',
          status: RegressionFindingStatus.remediated,
          cycleLabel: 'Cycle #12',
        ),
        RegressionFindingPreview(
          severityLabel: 'High',
          severityKind: 'high',
          code: 'CORS-MISCFG',
          title: 'Origin Wildcard on /auth',
          description:
              'Null origin headers accepted on sensitive account recovery API handler.',
          statusLabel: 'Verified Patched',
          status: RegressionFindingStatus.verifiedPatched,
          cycleLabel: 'Cycle #13',
        ),
        RegressionFindingPreview(
          severityLabel: 'Regression',
          severityKind: 'regression',
          code: 'SEC-HDR-09',
          title: 'Missing HSTS Max-Age',
          description:
              'Previously patched header was stripped during edge proxy migration.',
          statusLabel: 'Regression Detected',
          status: RegressionFindingStatus.regressionDetected,
          cycleLabel: 'Cycle #14',
          actionLabel: 'Request re-test',
        ),
      ],
    );
  }
}
