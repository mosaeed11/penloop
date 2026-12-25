// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_reporting_section.dart
//
// قسم "Tailored Reporting" في شاشة Landing (Stitch: Mobile 01 Landing):
// - Detailed Technical Report (شارة JSON / PDF) + قائمة مميزات + صندوق curl.
// - Executive Summary (شارة AUDIT READY) + قائمة مميزات + صندوق Overall Posture
//   Rating 94/100 مع شريط تقدم وشارتين.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import 'landing_primitives.dart';

class LandingReportingSection extends StatelessWidget {
  const LandingReportingSection({super.key});

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const LandingSectionHeading(
          eyebrow: 'TAILORED REPORTING',
          title: 'Actionable for engineers. Clear for leadership.',
          body: 'Two distinct, synchronized artifacts generated after every authorized run.',
        ),
        const SizedBox(height: 16),
        const _TechnicalReportCard(),
        const SizedBox(height: 16),
        const _ExecutiveSummaryCard(),
      ],
    );
  }
}

class _ReportHeader extends StatelessWidget {
  const _ReportHeader({
    required this.icon,
    required this.title,
    required this.subtitle,
    required this.badgeText,
    this.badgeBackground,
    this.badgeForeground,
    this.badgeBorder,
  });

  final IconData icon;
  final String title;
  final String subtitle;
  final String badgeText;
  final Color? badgeBackground;
  final Color? badgeForeground;
  final Color? badgeBorder;

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: Row(
            children: [
              LandingIconBox(icon: icon),
              const SizedBox(width: 8),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      title,
                      style: AppTypography.headlineSm.copyWith(
                        color: AppColors.onSurface,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      subtitle,
                      style: AppTypography.bodySm.copyWith(
                        color: AppColors.textOnSurfaceVariant,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
        const SizedBox(width: 8),
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
          decoration: BoxDecoration(
            color: badgeBackground ?? AppColors.surfaceLow,
            borderRadius: BorderRadius.circular(4),
            border: badgeBorder == null
                ? null
                : Border.all(color: badgeBorder!),
          ),
          child: Text(
            badgeText,
            style: AppTypography.codeSm.copyWith(
              color: badgeForeground ?? AppColors.textOnSurfaceVariant,
            ),
          ),
        ),
      ],
    );
  }
}

class _TechnicalReportCard extends StatelessWidget {
  const _TechnicalReportCard();

  @override
  Widget build(BuildContext context) {
    return LandingCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const _ReportHeader(
            icon: Icons.code,
            title: 'Detailed Technical Report',
            subtitle: 'For security engineers & developers',
            badgeText: 'JSON / PDF',
            badgeBorder: AppColors.surfaceVariant,
          ),
          const SizedBox(height: 8),
          Text(
            'Provides empirical evidence required to reproduce and fix issues '
            'immediately, without back-and-forth ambiguity.',
            style: AppTypography.bodyMd.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
          const SizedBox(height: 8),
          const _CheckList(items: [
            'Exact reproduction steps with curl commands and automated replay payloads',
            'Redacted request/response evidence preserving sensitive data',
            'CVSS v3.1 scoring breakdown with vector strings & exploitability metrics',
            'Definitive remediation guidance tailored to your backend framework',
          ]),
          const SizedBox(height: 8),
          Container(
            padding: const EdgeInsets.all(8),
            decoration: BoxDecoration(
              color: AppColors.inverseSurface,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Container(
                  padding: const EdgeInsets.only(bottom: 4),
                  decoration: BoxDecoration(
                    border: Border(
                      bottom: BorderSide(
                        color: AppColors.outline.withValues(alpha: 0.30),
                      ),
                    ),
                  ),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(
                          'curl proof-of-concept',
                          style: AppTypography.codeSm.copyWith(
                            color: AppColors.outlineVariant,
                          ),
                        ),
                      ),
                      Text(
                        'status: 200 OK',
                        style: AppTypography.codeSm.copyWith(
                          color: AppColors.primaryFixed,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 4),
                Text(
                  'POST /api/v1/sessions HTTP/2 -H "X-Forwarded-Host: evil.test"',
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.inverseOnSurface,
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _ExecutiveSummaryCard extends StatelessWidget {
  const _ExecutiveSummaryCard();

  @override
  Widget build(BuildContext context) {
    return LandingCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const _ReportHeader(
            icon: Icons.analytics_outlined,
            title: 'Executive Summary',
            subtitle: 'For CTOs, leadership & SOC2 auditors',
            badgeText: 'AUDIT READY',
            badgeBackground: AppColors.primaryFixed,
            badgeForeground: AppColors.onPrimaryFixedVariant,
          ),
          const SizedBox(height: 8),
          Text(
            'High-level posture visibility to satisfy compliance requirements and '
            'demonstrate steady risk reduction over time.',
            style: AppTypography.bodyMd.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
          const SizedBox(height: 8),
          const _CheckList(items: [
            'Normalized posture score (0–100) tracking security trajectory over quarters',
            'Longitudinal progress trends showing median time-to-remediate (MTTR)',
            'Fixed vulnerabilities count demonstrating ROI to executive stakeholders',
            'Immediate regression alerts when previous safety baselines degrade',
          ]),
          const SizedBox(height: 8),
          Container(
            padding: const EdgeInsets.all(8),
            decoration: BoxDecoration(
              color: AppColors.surfaceLow,
              borderRadius: BorderRadius.circular(8),
              border: Border.all(color: AppColors.surfaceVariant),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        'Overall Posture Rating',
                        style: AppTypography.codeSm.copyWith(
                          color: AppColors.textOnSurfaceVariant,
                        ),
                      ),
                    ),
                    Text(
                      '94 / 100',
                      style: AppTypography.headlineSm.copyWith(
                        color: AppColors.primaryTeal,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 8),
                ClipRRect(
                  borderRadius: BorderRadius.circular(999),
                  child: SizedBox(
                    height: 8,
                    child: Row(
                      children: [
                        Expanded(
                          flex: 94,
                          child: Container(color: AppColors.primaryTeal),
                        ),
                        Expanded(
                          flex: 6,
                          child: Container(color: AppColors.surfaceVariant),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 2),
                      decoration: BoxDecoration(
                        color: AppColors.primaryFixed,
                        borderRadius: BorderRadius.circular(4),
                      ),
                      child: Text(
                        '+8% from last month',
                        style: AppTypography.codeSm.copyWith(
                          color: AppColors.onPrimaryFixedVariant,
                        ),
                      ),
                    ),
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 2),
                      decoration: BoxDecoration(
                        color: AppColors.surfaceContainerLowest,
                        borderRadius: BorderRadius.circular(4),
                        border: Border.all(color: AppColors.surfaceVariant),
                      ),
                      child: Text(
                        '0 Unresolved Criticals',
                        style: AppTypography.codeSm.copyWith(
                          color: AppColors.onSurface,
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _CheckList extends StatelessWidget {
  const _CheckList({required this.items});

  final List<String> items;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (int i = 0; i < items.length; i++) ...[
          if (i > 0) const SizedBox(height: 4),
          LandingCheckItem(items[i]),
        ],
      ],
    );
  }
}
