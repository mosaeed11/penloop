// ==============================================================================
// ويدجت مشتركة: شارة مستوى الخطورة أو الحالة (Severity & Status Badge)
// - Critical / High / Medium / Low / Verified Clean / Regression
// - ارتفاع 24px، radius 6px، padding أفقي 8px (DESIGN.md)
// ==============================================================================
import 'package:flutter/material.dart';

import '../theme/app_colors.dart';
import '../theme/app_theme.dart';

enum SeverityLevel { critical, high, medium, low, verifiedClean, regression }

class SeverityBadge extends StatelessWidget {
  const SeverityBadge({
    super.key,
    required this.level,
    this.label,
    this.useMonospace = true,
  });

  final SeverityLevel level;
  final String? label;
  final bool useMonospace;

  @override
  Widget build(BuildContext context) {
    final _BadgeStyle style = _BadgeStyle.of(level);
    final TextStyle textStyle = useMonospace
        ? AppTypography.codeSm.copyWith(color: style.foreground)
        : AppTypography.labelCaps.copyWith(color: style.foreground);

    return Container(
      height: 24,
      padding: const EdgeInsets.symmetric(horizontal: 8),
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: style.background,
        borderRadius: BorderRadius.circular(6),
        border: Border.all(color: style.border),
      ),
      child: Text(
        label ?? style.label,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: textStyle,
      ),
    );
  }
}

class _BadgeStyle {
  const _BadgeStyle({
    required this.label,
    required this.background,
    required this.foreground,
    required this.border,
  });

  final String label;
  final Color background;
  final Color foreground;
  final Color border;

  static _BadgeStyle of(SeverityLevel level) {
    switch (level) {
      case SeverityLevel.critical:
        return const _BadgeStyle(
          label: 'Critical',
          background: AppColors.criticalSoft,
          foreground: AppColors.critical,
          border: AppColors.criticalBorder,
        );
      case SeverityLevel.high:
        return const _BadgeStyle(
          label: 'High',
          background: AppColors.highSoft,
          foreground: AppColors.high,
          border: AppColors.highBorder,
        );
      case SeverityLevel.medium:
        return const _BadgeStyle(
          label: 'Medium',
          background: AppColors.mediumSoft,
          foreground: AppColors.medium,
          border: AppColors.mediumBorder,
        );
      case SeverityLevel.low:
        return const _BadgeStyle(
          label: 'Low',
          background: AppColors.lowSoft,
          foreground: AppColors.low,
          border: AppColors.lowBorder,
        );
      case SeverityLevel.verifiedClean:
        return const _BadgeStyle(
          label: 'Verified Clean',
          background: AppColors.verifiedCleanSoft,
          foreground: AppColors.verifiedClean,
          border: AppColors.verifiedCleanBorder,
        );
      case SeverityLevel.regression:
        return const _BadgeStyle(
          label: 'Regression',
          background: AppColors.regressionSoft,
          foreground: AppColors.regression,
          border: AppColors.regressionBorder,
        );
    }
  }
}
