// ==============================================================================
// Feature: billing | Layer: presentation
// الملف: widgets/billing_toggle.dart
//
// مفتاح دورة الفوترة (Annual billing / Monthly billing) في شاشة Plans & Pricing
// (Stitch: Mobile 17): حاوية بحجم كامل بخلفية surface-container-low وحدود
// outline-variant/60، وكل زر له حالة نشطة (أبيض + حد primary/40 + نص primary).
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../data/models/plan_model.dart';

class BillingToggle extends StatelessWidget {
  const BillingToggle({
    super.key,
    required this.cycle,
    required this.onChanged,
  });

  final BillingCycle cycle;
  final ValueChanged<BillingCycle> onChanged;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.surfaceLow,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(
          color: AppColors.outlineVariant.withValues(alpha: 0.60),
        ),
      ),
      child: Row(
        children: [
          Expanded(
            child: _CycleButton(
              selected: cycle == BillingCycle.annual,
              onTap: () => onChanged(BillingCycle.annual),
              builder: (Color color) => Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Flexible(
                    child: Text(
                      'Annual billing',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: AppTypography.bodySm.copyWith(
                        color: color,
                        fontWeight: FontWeight.w600,
                        height: 20 / 13,
                      ),
                    ),
                  ),
                  const SizedBox(width: 6),
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 6,
                      vertical: 2,
                    ),
                    decoration: BoxDecoration(
                      color: AppColors.primaryFixed.withValues(alpha: 0.70),
                      borderRadius: BorderRadius.circular(4),
                    ),
                    child: Text(
                      'Save ~20%',
                      style: AppTypography.codeSm.copyWith(
                        color: AppColors.onPrimaryFixedVariant,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(width: 4),
          Expanded(
            child: _CycleButton(
              selected: cycle == BillingCycle.monthly,
              onTap: () => onChanged(BillingCycle.monthly),
              builder: (Color color) => Text(
                'Monthly billing',
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: AppTypography.bodySm.copyWith(
                  color: color,
                  fontWeight: FontWeight.w500,
                  height: 20 / 13,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _CycleButton extends StatelessWidget {
  const _CycleButton({
    required this.selected,
    required this.onTap,
    required this.builder,
  });

  final bool selected;
  final VoidCallback onTap;
  final Widget Function(Color color) builder;

  @override
  Widget build(BuildContext context) {
    final Color foreground =
        selected ? AppColors.primaryTeal : AppColors.textOnSurfaceVariant;

    return Semantics(
      button: true,
      selected: selected,
      child: Material(
        color: selected ? AppColors.surfaceContainerLowest : Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(8),
          side: selected
              ? BorderSide(
                  color: AppColors.primaryTeal.withValues(alpha: 0.40),
                )
              : BorderSide.none,
        ),
        elevation: 0,
        shadowColor: Colors.transparent,
        child: InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(8),
          child: Container(
            constraints: const BoxConstraints(minHeight: 44),
            alignment: Alignment.center,
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
            child: builder(foreground),
          ),
        ),
      ),
    );
  }
}
