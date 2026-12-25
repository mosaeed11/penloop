// ==============================================================================
// Feature: landing | Layer: data
// الملف: models/regression_preview_model.dart
//
// نماذج معاينة Regression Monitor في شاشة الهبوط (Stitch: Mobile 01 Landing).
// القيم مطابقة لمحتوى الـ Stitch reference (penloop_mobile_01_landing/code.html).
// ==============================================================================
import 'package:equatable/equatable.dart';

/// حالة الثغرة داخل المعاينة (تحدد اللون والأيقونة في الفوتر).
enum RegressionFindingStatus {
  /// تم إصلاحها في إصدار معين (أخضر - check).
  remediated,

  /// تم التحقق من الإصلاح (أخضر - check).
  verifiedPatched,

  /// عادت للظهور بعد إصلاح سابق (تحذير - Regression Detected).
  regressionDetected,
}

/// الثغرة الواحدة داخل كارت Regression Monitor.
class RegressionFindingPreview extends Equatable {
  const RegressionFindingPreview({
    required this.severityLabel,
    required this.severityKind,
    required this.code,
    required this.title,
    required this.description,
    required this.statusLabel,
    required this.status,
    required this.cycleLabel,
    this.actionLabel,
  });

  /// نص الشارة: Critical / High / Regression.
  final String severityLabel;

  /// نوع الشارة: critical | high | regression.
  final String severityKind;

  /// كود الثغرة (JetBrains Mono): CVE-2024-3400 / CORS-MISCFG / SEC-HDR-09.
  final String code;

  final String title;
  final String description;
  final String statusLabel;
  final RegressionFindingStatus status;

  /// رقم الدورة: Cycle #12 / Cycle #13.
  final String cycleLabel;

  /// زر الإجراء (Request re-test) يظهر فقط مع Regression Detected.
  final String? actionLabel;

  @override
  List<Object?> get props => [
        severityLabel,
        severityKind,
        code,
        title,
        description,
        statusLabel,
        status,
        cycleLabel,
        actionLabel,
      ];
}

/// بيانات كارت Regression Monitor كاملة.
class RegressionMonitorPreview extends Equatable {
  const RegressionMonitorPreview({
    required this.domain,
    required this.targetBadge,
    required this.cycleSummary,
    required this.monitorLabel,
    required this.findings,
  });

  /// الدومين المستهدف (JetBrains Mono): api.production-scope.net.
  final String domain;

  /// شارة الدورة: Weekly Target.
  final String targetBadge;

  /// ملخص الدورة: Cycle: #14 Completed.
  final String cycleSummary;

  /// حالة المراقبة: Regression Monitor Active.
  final String monitorLabel;

  final List<RegressionFindingPreview> findings;

  @override
  List<Object?> get props => [
        domain,
        targetBadge,
        cycleSummary,
        monitorLabel,
        findings,
      ];
}
