// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_reality_section.dart
//
// قسم "The Reality of Modern Web Risk" في شاشة Landing:
// - Eyebrow + عنوان + وصف.
// - 3 كروت (One-time audits go stale fast / Scanners without context miss
//   regressions / Fixes need independent re-testing) وفي كل كارت مربع أيقونة
//   + عنوان + وصف + سطر footer بخط Mono.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import 'landing_primitives.dart';

class LandingRealitySection extends StatelessWidget {
  const LandingRealitySection({super.key});

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const LandingSectionHeading(
          eyebrow: 'THE REALITY OF MODERN WEB RISK',
          title: 'Thousands of websites launch daily. Most are tested only once.',
          body: 'Web applications evolve with every commit, config push, and container '
              'rebuild. Static snapshots leave modern teams with false confidence.',
        ),
        const SizedBox(height: 16),
        const _RealityCard(
          icon: Icons.update_disabled,
          title: 'One-time audits go stale fast',
          body: 'Every code push, library update, or minor server tweak can quietly '
              'reopen past security holes. A clean PDF from six months ago does not '
              "protect yesterday's pull request.",
          footer: 'info · Staleness begins 72h post-audit',
        ),
        const SizedBox(height: 16),
        const _RealityCard(
          icon: Icons.filter_alt_off_outlined,
          title: 'Scanners without context miss regressions',
          body: 'Traditional scanners dump hundreds of low-signal alarms without '
              'knowing what was resolved last month. They fail to alert you when a '
              'previously fixed issue resurfaces in staging.',
          footer: 'info · Zero longitudinal tracking',
        ),
        const SizedBox(height: 16),
        const _RealityCard(
          icon: Icons.rule,
          title: 'Fixes need independent re-testing',
          body: 'Closing a ticket in Jira is not verification. You need definitive '
              'proof that an endpoint is immune to the exact vector without having '
              'created new blind spots in adjacent services.',
          footer: 'check_circle · Strict empirical re-execution',
          footerColor: AppColors.primaryTeal,
        ),
      ],
    );
  }
}

class _RealityCard extends StatelessWidget {
  const _RealityCard({
    required this.icon,
    required this.title,
    required this.body,
    required this.footer,
    this.footerColor,
  });

  final IconData icon;
  final String title;
  final String body;
  final String footer;
  final Color? footerColor;

  @override
  Widget build(BuildContext context) {
    return LandingCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          LandingIconBox(icon: icon),
          const SizedBox(height: 8),
          Text(
            title,
            style: AppTypography.headlineSm.copyWith(color: AppColors.onSurface),
          ),
          const SizedBox(height: 8),
          Text(
            body,
            style: AppTypography.bodyMd.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
          const SizedBox(height: 4),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.only(top: 4),
            decoration: const BoxDecoration(
              border: Border(
                top: BorderSide(color: AppColors.surfaceVariant, width: 1),
              ),
            ),
            child: Text(
              footer,
              style: AppTypography.codeSm.copyWith(
                color: footerColor ?? AppColors.textOnSurfaceVariant,
              ),
            ),
          ),
        ],
      ),
    );
  }
}
