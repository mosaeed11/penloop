// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/regression_preview_card.dart
//
// كارت معاينة لمراقبة الثغرات العائدة (Regression Monitor) في شاشة الهبوط.
// مطابق لـ Stitch: penloop_mobile_01_landing (كارت داكن inverse-surface
// يحتوي هيدر بالدومين + شارة الدورة + حالة المراقبة النابضة + 3 ثغرات).
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_shadows.dart';
import '../../../../core/theme/app_theme.dart';
import '../../data/models/regression_preview_model.dart';

class RegressionPreviewCard extends StatelessWidget {
  const RegressionPreviewCard({
    super.key,
    required this.preview,
    this.onRequestRetest,
  });

  final RegressionMonitorPreview preview;

  /// يُستدعى عند الضغط على زر "Request re-test" (يظهر مع Regression Detected).
  final VoidCallback? onRequestRetest;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      container: true,
      label: 'Regression Monitor',
      child: Container(
        width: double.infinity,
        padding: const EdgeInsets.all(16),
        decoration: BoxDecoration(
          color: AppColors.inverseSurface,
          borderRadius: BorderRadius.circular(12),
          boxShadow: AppShadows.sm,
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            _Header(preview: preview),
            const SizedBox(height: 16),
            for (int i = 0; i < preview.findings.length; i++) ...[
              if (i > 0) const SizedBox(height: 16),
              _FindingTile(
                finding: preview.findings[i],
                onRequestRetest: onRequestRetest,
              ),
            ],
          ],
        ),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.preview});

  final RegressionMonitorPreview preview;

  @override
  Widget build(BuildContext context) {
    final Color border = AppColors.outline.withValues(alpha: 0.30);

    return Container(
      padding: const EdgeInsets.only(bottom: 8),
      decoration: BoxDecoration(
        border: Border(bottom: BorderSide(color: border, width: 1)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Text(
                  preview.domain,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.inversePrimary,
                    height: 18 / 12 * 1.15,
                  ),
                ),
              ),
              const SizedBox(width: 8),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                decoration: BoxDecoration(
                  color: AppColors.primaryTeal.withValues(alpha: 0.30),
                  borderRadius: BorderRadius.circular(4),
                ),
                child: Text(
                  preview.targetBadge,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.primaryFixed,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          Row(
            children: [
              Expanded(
                child: Text(
                  preview.cycleSummary,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.outlineVariant,
                  ),
                ),
              ),
              const SizedBox(width: 8),
              const _PulseDot(),
              const SizedBox(width: 6),
              Flexible(
                child: Text(
                  preview.monitorLabel,
                  textAlign: TextAlign.end,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.primaryFixed,
                  ),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

/// نقطة نابضة (animate-pulse) بلون primary-fixed بجانب Regression Monitor Active.
class _PulseDot extends StatefulWidget {
  const _PulseDot();

  @override
  State<_PulseDot> createState() => _PulseDotState();
}

class _PulseDotState extends State<_PulseDot>
    with SingleTickerProviderStateMixin {
  late final AnimationController _controller = AnimationController(
    vsync: this,
    duration: const Duration(milliseconds: 1000),
  );

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    // احترام إعداد "تقليل الحركة" (ومفيد أيضاً في الاختبارات).
    if (MediaQuery.disableAnimationsOf(context)) {
      _controller.stop();
      _controller.value = 1;
    } else if (!_controller.isAnimating) {
      _controller.repeat(reverse: true);
    }
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return FadeTransition(
      opacity: Tween<double>(begin: 1, end: 0.45).animate(
        CurvedAnimation(parent: _controller, curve: Curves.easeInOut),
      ),
      child: Container(
        width: 8,
        height: 8,
        decoration: const BoxDecoration(
          color: AppColors.primaryFixed,
          shape: BoxShape.circle,
        ),
      ),
    );
  }
}

class _FindingTile extends StatelessWidget {
  const _FindingTile({required this.finding, this.onRequestRetest});

  final RegressionFindingPreview finding;
  final VoidCallback? onRequestRetest;

  @override
  Widget build(BuildContext context) {
    final Color tileColor = Color.alphaBlend(
      AppColors.onSurface.withValues(alpha: 0.40),
      AppColors.inverseSurface,
    );

    return Container(
      padding: const EdgeInsets.all(8),
      decoration: BoxDecoration(
        color: tileColor,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(
          color: AppColors.outline.withValues(alpha: 0.25),
          width: 1,
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              _FindingBadge(
                label: finding.severityLabel,
                kind: finding.severityKind,
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  finding.code,
                  textAlign: TextAlign.end,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.outlineVariant,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          Text(
            finding.title,
            style: AppTypography.headlineSm.copyWith(
              color: AppColors.inverseOnSurface,
            ),
          ),
          const SizedBox(height: 4),
          Text(
            finding.description,
            style: AppTypography.bodySm.copyWith(
              color: AppColors.outlineVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 8),
          Container(
            padding: const EdgeInsets.only(top: 4),
            decoration: BoxDecoration(
              border: Border(
                top: BorderSide(
                  color: AppColors.outline.withValues(alpha: 0.20),
                  width: 1,
                ),
              ),
            ),
            child: _Footer(finding: finding, onRequestRetest: onRequestRetest),
          ),
        ],
      ),
    );
  }
}

/// شارة الثغرة داخل الكارت الداكن (نفس ألوان Stitch:
/// Critical = error-container، High/Regression = tertiary-fixed).
class _FindingBadge extends StatelessWidget {
  const _FindingBadge({required this.label, required this.kind});

  final String label;
  final String kind;

  @override
  Widget build(BuildContext context) {
    final Color background;
    final Color foreground;
    switch (kind) {
      case 'critical':
        background = AppColors.errorContainer;
        foreground = AppColors.onErrorContainer;
      case 'high':
      case 'regression':
        background = AppColors.tertiaryFixed;
        foreground = AppColors.onTertiaryFixed;
      default:
        background = AppColors.tertiaryFixed;
        foreground = AppColors.onTertiaryFixed;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(4),
      ),
      child: Text(
        label,
        style: AppTypography.codeSm.copyWith(color: foreground),
      ),
    );
  }
}

class _Footer extends StatelessWidget {
  const _Footer({required this.finding, this.onRequestRetest});

  final RegressionFindingPreview finding;
  final VoidCallback? onRequestRetest;

  @override
  Widget build(BuildContext context) {
    final bool isRegression =
        finding.status == RegressionFindingStatus.regressionDetected;
    final Color statusColor =
        isRegression ? AppColors.tertiaryFixed : AppColors.primaryFixed;
    final IconData statusIcon =
        isRegression ? Icons.warning_amber : Icons.check;

    return Row(
      children: [
        Icon(statusIcon, size: 15, color: statusColor),
        const SizedBox(width: 4),
        Expanded(
          child: Text(
            finding.statusLabel,
            style: AppTypography.codeSm.copyWith(color: statusColor),
          ),
        ),
        if (isRegression && finding.actionLabel != null) ...[
          const SizedBox(width: 8),
          _RetestButton(
            label: finding.actionLabel!,
            onPressed: onRequestRetest,
          ),
        ] else if (finding.cycleLabel.isNotEmpty) ...[
          const SizedBox(width: 8),
          Text(
            finding.cycleLabel,
            style: AppTypography.codeSm.copyWith(
              color: AppColors.outlineVariant,
            ),
          ),
        ],
      ],
    );
  }
}

class _RetestButton extends StatelessWidget {
  const _RetestButton({required this.label, this.onPressed});

  final String label;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: Colors.transparent,
      child: InkWell(
        onTap: onPressed,
        borderRadius: BorderRadius.circular(4),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(4),
            border: Border.all(color: AppColors.primaryFixedDim, width: 1),
          ),
          child: Text(
            label,
            style: AppTypography.codeSm.copyWith(color: AppColors.primaryFixed),
          ),
        ),
      ),
    );
  }
}
