// ==============================================================================
// Feature: billing | Layer: presentation
// الملف: widgets/plan_card.dart
//
// كارت الباقة في شاشة Plans & Pricing (Stitch: Mobile 17):
// - Basic / Expert: حدود عادية (outline-variant/70) وظل خفيف.
// - Advanced (Recommended): حدود 2px بلون primary + شارة "Recommended" أعلى
//   الكارت + ظل md + زر أساسي بلون Teal.
// - السعر يتغير حسب دورة الفوترة (Annual / Monthly) من الـ PlanModel.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_shadows.dart';
import '../../../../core/theme/app_theme.dart';
import '../../../../core/widgets/app_button.dart';
import '../../data/models/plan_model.dart';

class PlanCard extends StatelessWidget {
  const PlanCard({
    super.key,
    required this.plan,
    required this.cycle,
    this.onSelect,
    this.isSubscribing = false,
    this.isSubscribed = false,
  });

  final PlanModel plan;
  final BillingCycle cycle;
  final VoidCallback? onSelect;

  /// هل هذه الباقة هي التي يتم الاشتراك بها الآن؟
  final bool isSubscribing;

  /// هل تم الاشتراك في هذه الباقة بنجاح؟
  final bool isSubscribed;

  @override
  Widget build(BuildContext context) {
    final bool recommended = plan.isRecommended;
    final BorderRadius radius = BorderRadius.circular(16);
    final Border border = recommended
        ? Border.all(color: AppColors.primaryTeal, width: 2)
        : Border.all(
            color: AppColors.outlineVariant.withValues(alpha: 0.70),
          );

    final Widget card = Container(
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surfaceContainerLowest,
        borderRadius: radius,
        border: border,
        boxShadow: recommended ? AppShadows.md : AppShadows.sm,
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          // Tier + scope label
          Row(
            children: [
              Text(
                plan.tierLabel.toUpperCase(),
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.primaryTeal,
                  letterSpacing: 0.6,
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  plan.scopeLabel,
                  textAlign: TextAlign.end,
                  style: AppTypography.bodySm.copyWith(
                    color: AppColors.textOnSurfaceVariant,
                    height: 20 / 13,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 6),
          Text(
            plan.name,
            style: AppTypography.headlineMd.copyWith(
              fontWeight: FontWeight.w700,
              color: AppColors.onSurface,
            ),
          ),
          const SizedBox(height: 6),
          Text(
            plan.tagline,
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 20),
          // Price
          Row(
            crossAxisAlignment: CrossAxisAlignment.baseline,
            textBaseline: TextBaseline.alphabetic,
            children: [
              Text(
                '\$${plan.priceFor(cycle)}',
                style: AppTypography.displayLg.copyWith(
                  fontWeight: FontWeight.w700,
                  letterSpacing: -1.2,
                  color: AppColors.onSurface,
                ),
              ),
              const SizedBox(width: 6),
              Text(
                '/ month',
                style: AppTypography.bodyMd.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          Text(
            plan.noteFor(cycle),
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 20),
          Container(height: 1, color: AppColors.outlineVariant.withValues(alpha: 0.50)),
          const SizedBox(height: 20),
          Text(
            plan.featuresTitle.toUpperCase(),
            style: AppTypography.codeSm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              letterSpacing: 0.6,
            ),
          ),
          const SizedBox(height: 12),
          for (int i = 0; i < plan.features.length; i++) ...[
            if (i > 0) const SizedBox(height: 10),
            _FeatureLine(text: plan.features[i]),
          ],
          const SizedBox(height: 20),
          AppButton(
            label: isSubscribed ? 'Current Plan' : plan.ctaLabel,
            isLoading: isSubscribing,
            variant: recommended
                ? AppButtonVariant.primary
                : AppButtonVariant.secondary,
            borderColor: recommended ? null : AppColors.outlineVariant,
            onPressed: onSelect,
          ),
        ],
      ),
    );

    if (!recommended) return card;

    // Recommended badge positioned over the top border.
    return Stack(
      clipBehavior: Clip.none,
      children: [
        Padding(padding: const EdgeInsets.only(top: 8), child: card),
        Positioned(
          top: 0,
          left: 24,
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 2),
            decoration: BoxDecoration(
              color: AppColors.primaryTeal,
              borderRadius: BorderRadius.circular(999),
              boxShadow: AppShadows.sm,
            ),
            child: Text(
              'RECOMMENDED',
              style: AppTypography.codeSm.copyWith(
                color: AppColors.onPrimary,
                letterSpacing: 0.6,
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _FeatureLine extends StatelessWidget {
  const _FeatureLine({required this.text});

  final String text;

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Padding(
          padding: EdgeInsets.only(top: 1),
          child: Icon(
            Icons.check_circle,
            size: 18,
            color: AppColors.primaryTeal,
          ),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Text(
            text,
            style: AppTypography.bodySm.copyWith(
              color: AppColors.onSurface,
              height: 20 / 13,
            ),
          ),
        ),
      ],
    );
  }
}
