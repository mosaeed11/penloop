// ==============================================================================
// Feature: billing | Layer: presentation
// الملف: widgets/billing_sections.dart
//
// الأقسام التالية لشاشة Plans & Pricing (Stitch: Mobile 17):
// - RulesOfEngagementCard: كارت Deterministic Rules of Engagement.
// - FeatureBreakdownSection: Comprehensive Feature Breakdown (5 كروت مقارنة).
// - MethodologyCard: Methodology + رسم Verification pipeline (SVG -> Widgets).
// - BillingFooter: فوتر شاشة الباقات.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../data/models/plan_model.dart';

// ------------------------------------------------------------------------------
// Deterministic Rules of Engagement
// ------------------------------------------------------------------------------
class RulesOfEngagementCard extends StatelessWidget {
  const RulesOfEngagementCard({super.key});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.primaryFixed.withValues(alpha: 0.25),
        borderRadius: BorderRadius.circular(16),
        border: Border.all(
          color: AppColors.primaryTeal.withValues(alpha: 0.25),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Container(
                width: 40,
                height: 40,
                decoration: BoxDecoration(
                  color: AppColors.primaryFixed,
                  borderRadius: BorderRadius.circular(12),
                ),
                alignment: Alignment.center,
                child: const Icon(
                  Icons.verified_user_outlined,
                  size: 22,
                  color: AppColors.onPrimaryFixedVariant,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  'Deterministic Rules of Engagement',
                  style: AppTypography.headlineSm.copyWith(
                    fontWeight: FontWeight.w700,
                    color: AppColors.onSurface,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 16),
          Text(
            'All plans include mandatory DNS TXT proof of ownership, cryptographically '
            'signed scope records, and strictly non-destructive testing boundaries. '
            'Testing never commences without validated domain delegation.',
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 16),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                decoration: BoxDecoration(
                  color: AppColors.surfaceContainerLowest,
                  borderRadius: BorderRadius.circular(6),
                  border: Border.all(
                    color: AppColors.outlineVariant.withValues(alpha: 0.70),
                  ),
                ),
                child: Text(
                  'RFC 9116 / security.txt',
                  style: AppTypography.codeSm.copyWith(color: AppColors.onSurface),
                ),
              ),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                decoration: BoxDecoration(
                  color: AppColors.primaryFixed.withValues(alpha: 0.70),
                  borderRadius: BorderRadius.circular(6),
                ),
                child: Text(
                  'Compliant Spec',
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.onPrimaryFixedVariant,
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

// ------------------------------------------------------------------------------
// Comprehensive Feature Breakdown
// ------------------------------------------------------------------------------
class FeatureBreakdownSection extends StatelessWidget {
  const FeatureBreakdownSection({super.key, required this.rows});

  final List<FeatureComparisonRow> rows;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          'Comprehensive Feature Breakdown',
          style: AppTypography.headlineMd.copyWith(
            fontWeight: FontWeight.w700,
            color: AppColors.onSurface,
          ),
        ),
        const SizedBox(height: 8),
        Text(
          'Engineered for engineering transparency. Clear boundaries with zero '
          'hidden surcharges.',
          style: AppTypography.bodySm.copyWith(
            color: AppColors.textOnSurfaceVariant,
            height: 20 / 13,
          ),
        ),
        const SizedBox(height: 16),
        for (int i = 0; i < rows.length; i++) ...[
          if (i > 0) const SizedBox(height: 16),
          _ComparisonCard(row: rows[i]),
        ],
      ],
    );
  }
}

class _ComparisonCard extends StatelessWidget {
  const _ComparisonCard({required this.row});

  final FeatureComparisonRow row;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: AppColors.surfaceContainerLowest,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(
          color: AppColors.outlineVariant.withValues(alpha: 0.70),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            row.feature,
            style: AppTypography.headlineSm.copyWith(
              fontWeight: FontWeight.w700,
              color: AppColors.onSurface,
            ),
          ),
          const SizedBox(height: 4),
          Text(
            row.subtitle,
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 12),
          _ComparisonLine(
            tier: 'BASIC',
            value: row.basic,
            highlighted: row.basicHighlighted,
            muted: row.basicMuted,
          ),
          const _RowDivider(),
          _ComparisonLine(
            tier: 'ADVANCED',
            value: row.advanced,
            highlighted: row.advancedHighlighted,
            muted: row.advancedMuted,
          ),
          const _RowDivider(),
          _ComparisonLine(
            tier: 'EXPERT',
            value: row.expert,
            highlighted: row.expertHighlighted,
            muted: row.expertMuted,
            isLast: true,
          ),
        ],
      ),
    );
  }
}

class _RowDivider extends StatelessWidget {
  const _RowDivider();

  @override
  Widget build(BuildContext context) {
    return Container(
      height: 1,
      color: AppColors.outlineVariant.withValues(alpha: 0.40),
    );
  }
}

class _ComparisonLine extends StatelessWidget {
  const _ComparisonLine({
    required this.tier,
    required this.value,
    required this.highlighted,
    required this.muted,
    this.isLast = false,
  });

  final String tier;
  final String value;
  final bool highlighted;
  final bool muted;
  final bool isLast;

  @override
  Widget build(BuildContext context) {
    final Color valueColor;
    final FontWeight valueWeight;
    if (highlighted) {
      valueColor = AppColors.primaryTeal;
      valueWeight = FontWeight.w600;
    } else if (muted) {
      valueColor = AppColors.textOnSurfaceVariant;
      valueWeight = FontWeight.w400;
    } else {
      valueColor = AppColors.onSurface;
      valueWeight = FontWeight.w500;
    }

    return Padding(
      padding: EdgeInsets.symmetric(vertical: isLast ? 0 : 8),
      child: Row(
        children: [
          Expanded(
            child: Text(
              tier,
              style: AppTypography.codeSm.copyWith(
                color: AppColors.textOnSurfaceVariant,
                letterSpacing: 0.3,
              ),
            ),
          ),
          const SizedBox(width: 12),
          Flexible(
            child: Text(
              value,
              textAlign: TextAlign.end,
              style: AppTypography.bodySm.copyWith(
                color: valueColor,
                fontWeight: valueWeight,
                height: 20 / 13,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ------------------------------------------------------------------------------
// Methodology + Verification pipeline
// ------------------------------------------------------------------------------
class MethodologyCard extends StatelessWidget {
  const MethodologyCard({super.key});

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: AppColors.surfaceLow,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(
          color: AppColors.outlineVariant.withValues(alpha: 0.70),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'METHODOLOGY',
            style: AppTypography.codeSm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              letterSpacing: 0.6,
            ),
          ),
          const SizedBox(height: 10),
          Text(
            'Engineered for Clean Engineering Retests',
            style: AppTypography.headlineSm.copyWith(
              fontWeight: FontWeight.w700,
              color: AppColors.onSurface,
            ),
          ),
          const SizedBox(height: 10),
          Text(
            'We don\'t provide "magic auto-fix" buttons that break production '
            'configurations. Security engineering requires deterministic code patches, '
            'followed by an immediate automated re-test to confirm eradication.',
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
              height: 20 / 13,
            ),
          ),
          const SizedBox(height: 16),
          const _VerificationPipeline(),
        ],
      ),
    );
  }
}

/// رسم الـ Verification pipeline (Prove DNS → Audit Scan → Verified Re-test)
/// مبني بالـ Widgets بدلاً من SVG.
class _VerificationPipeline extends StatelessWidget {
  const _VerificationPipeline();

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      height: 80,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          _PipelineNode(
            label: 'PROVE DNS',
            width: 72,
            height: 40,
            background: AppColors.surfaceContainerLowest,
            foreground: AppColors.onSurface,
            border: AppColors.outlineVariant.withValues(alpha: 0.70),
          ),
          const _PipelineArrow(),
          _PipelineNode(
            label: 'AUDIT SCAN',
            width: 80,
            height: 40,
            background: AppColors.surfaceContainerLowest,
            foreground: AppColors.onSurface,
            border: AppColors.outlineVariant.withValues(alpha: 0.70),
          ),
          const _PipelineArrow(),
          const Expanded(
            child: _PipelineNode(
              label: 'VERIFIED RE-TEST',
              subtitle: 'Patched & Clean',
              height: 50,
              background: AppColors.primaryTeal,
              foreground: AppColors.onPrimary,
              subtitleColor: AppColors.primaryFixed,
              border: AppColors.primaryTeal,
              bold: true,
            ),
          ),
        ],
      ),
    );
  }
}

class _PipelineNode extends StatelessWidget {
  const _PipelineNode({
    required this.label,
    required this.height,
    required this.background,
    required this.foreground,
    required this.border,
    this.width,
    this.subtitle,
    this.subtitleColor,
    this.bold = false,
  });

  final String label;
  final double? width;
  final double height;
  final Color background;
  final Color foreground;
  final Color border;
  final String? subtitle;
  final Color? subtitleColor;
  final bool bold;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: width,
      height: height,
      padding: const EdgeInsets.symmetric(horizontal: 4),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(6),
        border: Border.all(color: border),
      ),
      alignment: Alignment.center,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          FittedBox(
            fit: BoxFit.scaleDown,
            child: Text(
              label,
              maxLines: 1,
              textAlign: TextAlign.center,
              style: AppTypography.codeSm.copyWith(
                fontSize: 10,
                height: 14 / 10,
                color: foreground,
                fontWeight: bold ? FontWeight.w600 : FontWeight.w500,
              ),
            ),
          ),
          if (subtitle != null) ...[
            const SizedBox(height: 2),
            FittedBox(
              fit: BoxFit.scaleDown,
              child: Text(
                subtitle!,
                maxLines: 1,
                textAlign: TextAlign.center,
                style: AppTypography.bodySm.copyWith(
                  fontSize: 8,
                  height: 12 / 8,
                  color: subtitleColor ?? foreground,
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _PipelineArrow extends StatelessWidget {
  const _PipelineArrow();

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 3),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          _dash(),
          _dash(),
          _dash(),
          Icon(
            Icons.arrow_forward,
            size: 12,
            color: AppColors.primaryTeal,
          ),
        ],
      ),
    );
  }

  Widget _dash() {
    return Container(
      width: 3,
      height: 2,
      margin: const EdgeInsets.only(right: 2),
      color: AppColors.primaryTeal,
    );
  }
}

// ------------------------------------------------------------------------------
// Footer
// ------------------------------------------------------------------------------
class BillingFooter extends StatelessWidget {
  const BillingFooter({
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
          Row(
            children: [
              Text(
                'PenLoop',
                style: AppTypography.headlineSm.copyWith(
                  fontWeight: FontWeight.w700,
                  color: AppColors.onSurface,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: FittedBox(
                  fit: BoxFit.scaleDown,
                  alignment: Alignment.centerRight,
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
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
                          color: AppColors.textOnSurfaceVariant,
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 16),
          Wrap(
            spacing: 16,
            runSpacing: 0,
            children: [
              _FooterLink(label: 'How it Works', onTap: onHowItWorks),
              _FooterLink(
                  label: 'Rules of Engagement', onTap: onRulesOfEngagement),
              _FooterLink(
                  label: 'Privacy & Security', onTap: onPrivacyAndSecurity),
              _FooterLink(label: 'Documentation', onTap: onDocumentation),
            ],
          ),
          const SizedBox(height: 16),
          Text(
            '© 2025 PenLoop Security Inc. Continuous verification without noise.',
            style: AppTypography.bodySm.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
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
