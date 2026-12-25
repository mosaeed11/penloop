// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_hero_section.dart
//
// قسم الـ Hero في شاشة Landing (Stitch: Mobile 01 Landing):
// - Eyebrow بخط JetBrains Mono بلون Teal.
// - عنوان رئيسي headline-lg-mobile (24px bold).
// - وصف body-md بلون on-surface-variant.
// - زر أساسي "Get Started" + زر نصي "See how verification works".
// - قائمة الثقة: DNS ownership / Explicit written scope / Zero unauthorized testing.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../../../core/widgets/app_button.dart';
import 'landing_primitives.dart';

class LandingHeroSection extends StatelessWidget {
  const LandingHeroSection({
    super.key,
    required this.onGetStarted,
    required this.onSeeHowVerificationWorks,
  });

  final VoidCallback onGetStarted;
  final VoidCallback onSeeHowVerificationWorks;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const LandingEyebrow('SCHEDULED ENGINE V2.4 / ZERO NOISE VERIFICATION'),
        const SizedBox(height: 16),
        Text(
          'Continuous web penetration testing that remembers your past vulnerabilities.',
          style: AppTypography.headlineLgMobile.copyWith(
            fontWeight: FontWeight.w700,
            letterSpacing: -0.6,
            color: AppColors.onSurface,
          ),
        ),
        const SizedBox(height: 16),
        Text(
          'Most websites are tested once or never, even as updates quietly reopen past '
          'security holes. PenLoop runs authorized, periodic security assessments, '
          'verifies when issues are fixed, and catches regressions.',
          style: AppTypography.bodyMd.copyWith(
            color: AppColors.textOnSurfaceVariant,
          ),
        ),
        const SizedBox(height: 16),
        AppButton(
          label: 'Get Started',
          trailingIcon: Icons.arrow_forward,
          onPressed: onGetStarted,
        ),
        const SizedBox(height: 8),
        AppButton(
          label: 'See how verification works',
          icon: Icons.verified_user_outlined,
          variant: AppButtonVariant.ghost,
          onPressed: onSeeHowVerificationWorks,
        ),
        const SizedBox(height: 16),
        Container(
          padding: const EdgeInsets.only(top: 4),
          decoration: const BoxDecoration(
            border: Border(
              top: BorderSide(color: AppColors.surfaceVariant, width: 1),
            ),
          ),
          child: const Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              _TrustItem(icon: Icons.dns_outlined, label: 'Strict DNS ownership verification'),
              SizedBox(height: 4),
              _TrustItem(icon: Icons.gavel, label: 'Explicit written scope'),
              SizedBox(height: 4),
              _TrustItem(icon: Icons.shield_outlined, label: 'Zero unauthorized testing'),
            ],
          ),
        ),
      ],
    );
  }
}

class _TrustItem extends StatelessWidget {
  const _TrustItem({required this.icon, required this.label});

  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Icon(icon, size: 16, color: AppColors.primaryTeal),
        const SizedBox(width: 8),
        Expanded(
          child: Text(
            label,
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
        ),
      ],
    );
  }
}
