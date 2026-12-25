// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_cta_sections.dart
//
// الأقسام الختامية لشاشة Landing (Stitch: Mobile 01 Landing):
// - SpecialistEscalationCard: طلب مراجعة خبير بشري (Request Expert Review).
// - LandingFinalCtaCard: كارت CTA بلون secondary-container (Verify My Domain /
//   Start Free Assessment + No credit card required · Cancel anytime).
// - LandingFooter: فوتر رمادي فاتح (surface-container-low) بروابط + حالة المحرك.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../../../core/widgets/app_button.dart';
import '../../../../core/widgets/penloop_brand.dart';
import 'landing_primitives.dart';

/// شريط التصعيد إلى خبير بشري (On-Demand Specialist Escalation).
class SpecialistEscalationCard extends StatelessWidget {
  const SpecialistEscalationCard({super.key, this.onRequestExpertReview});

  final VoidCallback? onRequestExpertReview;

  @override
  Widget build(BuildContext context) {
    return LandingCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Align(
            alignment: Alignment.centerLeft,
            child: LandingIconBox(icon: Icons.support_agent),
          ),
          const SizedBox(height: 8),
          const LandingEyebrow('ON-DEMAND SPECIALIST ESCALATION'),
          const SizedBox(height: 4),
          Text(
            'Need deeper investigation into complex attack chains?',
            style: AppTypography.headlineSm.copyWith(color: AppColors.onSurface),
          ),
          const SizedBox(height: 8),
          Text(
            'When multiple findings chain together or an anomalous business logic '
            'flaw emerges, automated tooling is only part of the answer. You can '
            'request a certified human penetration tester to validate and deep-dive '
            'the attack path with a single click.',
            style: AppTypography.bodyMd.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
          const SizedBox(height: 8),
          AppButton(
            label: 'Request Expert Review',
            trailingIcon: Icons.open_in_new,
            variant: AppButtonVariant.secondary,
            onPressed: onRequestExpertReview,
          ),
        ],
      ),
    );
  }
}

/// كارت الـ CTA النهائي بخلفية secondary-container.
class LandingFinalCtaCard extends StatelessWidget {
  const LandingFinalCtaCard({
    super.key,
    required this.onVerifyDomain,
    required this.onStartFreeAssessment,
  });

  final VoidCallback onVerifyDomain;
  final VoidCallback onStartFreeAssessment;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: AppColors.secondaryContainer,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.primaryFixedDim),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Container(
            width: 36,
            height: 36,
            decoration: BoxDecoration(
              color: AppColors.surfaceContainerLowest,
              borderRadius: BorderRadius.circular(8),
            ),
            alignment: Alignment.center,
            child: const Icon(
              Icons.domain_verification_outlined,
              size: 20,
              color: AppColors.primaryTeal,
            ),
          ),
          const SizedBox(height: 8),
          Text(
            'Ready to safeguard your website over time?',
            style: AppTypography.headlineLgMobile.copyWith(
              fontWeight: FontWeight.w700,
              letterSpacing: -0.6,
              color: AppColors.onSecondaryContainer,
            ),
          ),
          const SizedBox(height: 8),
          Text(
            'Authorize your primary endpoint in under 3 minutes. No invasive agents, '
            'zero production disruption, and guaranteed explicit scope limits.',
            style: AppTypography.bodyMd.copyWith(
              color: AppColors.onSecondaryFixedVariant,
            ),
          ),
          const SizedBox(height: 8),
          AppButton(
            label: 'Verify My Domain',
            trailingIcon: Icons.arrow_forward,
            onPressed: onVerifyDomain,
          ),
          const SizedBox(height: 8),
          AppButton(
            label: 'Start Free Assessment',
            variant: AppButtonVariant.secondary,
            borderColor: AppColors.outlineVariant,
            onPressed: onStartFreeAssessment,
          ),
          const SizedBox(height: 8),
          const _NoCardNote(),
        ],
      ),
    );
  }
}

class _NoCardNote extends StatelessWidget {
  const _NoCardNote();

  @override
  Widget build(BuildContext context) {
    final TextStyle style = AppTypography.bodySm.copyWith(
      color: AppColors.onSecondaryFixedVariant,
    );
    return Wrap(
      alignment: WrapAlignment.center,
      crossAxisAlignment: WrapCrossAlignment.center,
      spacing: 6,
      runSpacing: 2,
      children: [
        Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.check, size: 15, color: AppColors.primaryTeal),
            const SizedBox(width: 4),
            Text('No credit card required', style: style),
          ],
        ),
        Text('·', style: style),
        Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.check, size: 15, color: AppColors.primaryTeal),
            const SizedBox(width: 4),
            Text('Cancel anytime', style: style),
          ],
        ),
      ],
    );
  }
}

/// فوتر شاشة Landing.
class LandingFooter extends StatelessWidget {
  const LandingFooter({
    super.key,
    required this.onHowItWorks,
    required this.onRulesOfEngagement,
    required this.onPrivacyAndSecurity,
    required this.onDocumentation,
  });

  final VoidCallback onHowItWorks;
  final VoidCallback onRulesOfEngagement;
  final VoidCallback onPrivacyAndSecurity;
  final VoidCallback onDocumentation;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      color: AppColors.surfaceLow,
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 40),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const PenLoopBrand(trackingTight: false),
          const SizedBox(height: 16),
          _FooterLink(label: 'How it Works', onTap: onHowItWorks),
          _FooterLink(label: 'Rules of Engagement', onTap: onRulesOfEngagement),
          _FooterLink(label: 'Privacy & Security', onTap: onPrivacyAndSecurity),
          _FooterLink(label: 'Documentation', onTap: onDocumentation),
          const SizedBox(height: 16),
          Text(
            '© 2025 PenLoop Security Inc. Continuous verification without noise.',
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
          const SizedBox(height: 16),
          Row(
            children: [
              Container(
                width: 8,
                height: 8,
                decoration: const BoxDecoration(
                  color: AppColors.primaryTeal,
                  shape: BoxShape.circle,
                ),
              ),
              const SizedBox(width: 8),
              Text(
                'Engine v2.4 Operational',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.primaryTeal,
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

class _FooterLink extends StatelessWidget {
  const _FooterLink({required this.label, required this.onTap});

  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(4),
      child: Container(
        constraints: const BoxConstraints(minHeight: 44),
        alignment: Alignment.centerLeft,
        child: Text(
          label,
          style: AppTypography.bodySm.copyWith(
            color: AppColors.textOnSurfaceVariant,
            height: 20 / 13,
          ),
        ),
      ),
    );
  }
}
