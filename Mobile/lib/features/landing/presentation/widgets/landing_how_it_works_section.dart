// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_how_it_works_section.dart
//
// قسم "How PenLoop Works" في شاشة Landing (Stitch: Mobile 01 Landing):
// 4 خطوات مرقمة (01..04) وكل خطوة كارت يحتوي عنوان + وصف + مربع توضيحي صغير:
// 01 Verify your domain       → DNS TXT record + زر نسخ (Copy Token).
// 02 Authorize the scope      → Included / Excluded endpoints.
// 03 We test & report         → Diff Engine: Previous → Remediated → Regression.
// 04 You fix & we re-test     → زر Request re-test.
// ==============================================================================
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import 'landing_primitives.dart';

class LandingHowItWorksSection extends StatelessWidget {
  const LandingHowItWorksSection({super.key, this.onRequestRetest});

  /// يُستدعى عند الضغط على زر "Request re-test" في الخطوة 04.
  final VoidCallback? onRequestRetest;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const LandingSectionHeading(
          eyebrow: 'DISCIPLINED SECURITY LIFECYCLE',
          title: 'How PenLoop Works',
          body: 'A four-step cycle rooted in verifiable domain ownership, mutually '
              'signed scope rules, and continuous verification.',
        ),
        const SizedBox(height: 16),
        const _StepCard(
          number: '01',
          tag: 'PRE-FLIGHT VERIFICATION',
          title: 'Verify your domain',
          body: 'Prove ownership instantly via a simple DNS TXT record or verified '
              'HTTP header. No unverified domain can ever be targeted or scanned.',
          demo: _DnsVerificationDemo(),
        ),
        const SizedBox(height: 16),
        const _StepCard(
          number: '02',
          tag: 'RULES OF ENGAGEMENT',
          title: 'Authorize the scope',
          body: 'Explicitly define allowed endpoints, excluded paths (e.g., '
              'destructive billing webhooks), and testing rules of engagement down '
              'to the HTTP method.',
          demo: _ScopeDemo(),
        ),
        const SizedBox(height: 16),
        const _StepCard(
          number: '03',
          tag: 'AUTOMATED ENGINE',
          title: 'We test & report',
          body: 'Automated deep penetration tests run on your preferred schedule '
              '(weekly or monthly), comparing findings against previous runs to '
              'highlight regressions.',
          demo: _DiffEngineDemo(),
        ),
        const SizedBox(height: 16),
        _StepCard(
          number: '04',
          tag: 'REMEDIATION CLOSURE',
          title: 'You fix & we re-test',
          body: 'Your engineering team applies the patch. Trigger an authorized, '
              'single-click re-test anytime to verify remediation without waiting '
              'for the next scan cycle.',
          demo: _RetestDemo(onPressed: onRequestRetest),
        ),
      ],
    );
  }
}

class _StepCard extends StatelessWidget {
  const _StepCard({
    required this.number,
    required this.tag,
    required this.title,
    required this.body,
    required this.demo,
  });

  final String number;
  final String tag;
  final String title;
  final String body;
  final Widget demo;

  @override
  Widget build(BuildContext context) {
    return LandingCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            crossAxisAlignment: CrossAxisAlignment.baseline,
            textBaseline: TextBaseline.alphabetic,
            children: [
              Text(
                number,
                style: AppTypography.codeMd.copyWith(
                  color: AppColors.primaryTeal,
                  fontWeight: FontWeight.w600,
                ),
              ),
              const SizedBox(width: 8),
              Flexible(
                child: Text(
                  tag,
                  textAlign: TextAlign.end,
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.textOnSurfaceVariant,
                    letterSpacing: 0.6,
                  ),
                ),
              ),
            ],
          ),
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
          const SizedBox(height: 8),
          Container(
            padding: const EdgeInsets.all(8),
            decoration: BoxDecoration(
              color: AppColors.surfaceLow,
              borderRadius: BorderRadius.circular(8),
              border: Border.all(color: AppColors.surfaceVariant),
            ),
            child: demo,
          ),
        ],
      ),
    );
  }
}

// ------------------------------------------------------------------------------
// Step 01 — DNS TXT verification demo (with working Copy Token)
// ------------------------------------------------------------------------------
class _DnsVerificationDemo extends StatelessWidget {
  const _DnsVerificationDemo();

  static const String token = 'penloop-verification=pl_live_9f81bc28d701';

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
              decoration: BoxDecoration(
                color: AppColors.surfaceContainerLowest,
                borderRadius: BorderRadius.circular(4),
                border: Border.all(color: AppColors.surfaceVariant),
              ),
              child: Text(
                'TYPE: TXT',
                style: AppTypography.codeSm.copyWith(color: AppColors.onSurface),
              ),
            ),
            const SizedBox(width: 8),
            Expanded(
              child: FittedBox(
                fit: BoxFit.scaleDown,
                alignment: Alignment.centerRight,
                child: Text(
                  'Ready for validation',
                  style: AppTypography.codeSm.copyWith(color: AppColors.primaryTeal),
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 4),
        const _DnsTokenBox(),
      ],
    );
  }
}

class _DnsTokenBox extends StatefulWidget {
  const _DnsTokenBox();

  @override
  State<_DnsTokenBox> createState() => _DnsTokenBoxState();
}

class _DnsTokenBoxState extends State<_DnsTokenBox> {
  bool _copied = false;

  Future<void> _copy() async {
    await Clipboard.setData(const ClipboardData(text: _DnsVerificationDemo.token));
    if (!mounted) return;
    setState(() => _copied = true);
    await Future<void>.delayed(const Duration(milliseconds: 1800));
    if (!mounted) return;
    setState(() => _copied = false);
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(8),
      decoration: BoxDecoration(
        color: AppColors.inverseSurface,
        borderRadius: BorderRadius.circular(4),
      ),
      child: Row(
        children: [
          Expanded(
            child: Text(
              _DnsVerificationDemo.token,
              style: AppTypography.codeSm.copyWith(
                color: AppColors.primaryFixed,
                height: 18 / 12 * 1.1,
              ),
            ),
          ),
          Semantics(
            button: true,
            label: _copied ? 'Copied' : 'Copy TXT record',
            child: InkWell(
              onTap: _copy,
              borderRadius: BorderRadius.circular(8),
              child: SizedBox(
                width: 44,
                height: 44,
                child: Icon(
                  _copied ? Icons.check : Icons.content_copy,
                  size: 18,
                  color: _copied
                      ? AppColors.primaryFixed
                      : AppColors.outlineVariant,
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ------------------------------------------------------------------------------
// Step 02 — Scope enforcement demo
// ------------------------------------------------------------------------------
class _ScopeDemo extends StatelessWidget {
  const _ScopeDemo();

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                'SCOPE ENFORCEMENT',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
            ),
            const SizedBox(width: 8),
            Text(
              'Boundaries Locked',
              style: AppTypography.codeSm.copyWith(color: AppColors.primaryTeal),
            ),
          ],
        ),
        const SizedBox(height: 4),
        Row(
          children: [
            const Icon(Icons.check, size: 16, color: AppColors.primaryTeal),
            const SizedBox(width: 6),
            Expanded(
              child: Text(
                'Included: api.v1.*, *.checkout',
                style: AppTypography.codeSm.copyWith(color: AppColors.onSurface),
              ),
            ),
          ],
        ),
        const SizedBox(height: 4),
        Row(
          children: [
            const Icon(Icons.block, size: 16, color: AppColors.error),
            const SizedBox(width: 6),
            Expanded(
              child: Text(
                'Excluded: /internal/purge, /billing/charge',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
            ),
          ],
        ),
      ],
    );
  }
}

// ------------------------------------------------------------------------------
// Step 03 — Diff engine demo
// ------------------------------------------------------------------------------
class _DiffEngineDemo extends StatelessWidget {
  const _DiffEngineDemo();

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Row(
          children: [
            Expanded(
              child: Text(
                'DIFF ENGINE',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
            ),
            const SizedBox(width: 8),
            Flexible(
              child: Text(
                'Regression Detection Active',
                textAlign: TextAlign.end,
                style: AppTypography.codeSm.copyWith(color: AppColors.primaryTeal),
              ),
            ),
          ],
        ),
        const SizedBox(height: 4),
        Container(
          padding: const EdgeInsets.all(8),
          decoration: BoxDecoration(
            color: AppColors.surfaceContainerLowest,
            borderRadius: BorderRadius.circular(4),
          ),
          child: Wrap(
            spacing: 6,
            runSpacing: 4,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              Text(
                'Previous: 4 open',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
              const Icon(Icons.arrow_forward,
                  size: 16, color: AppColors.textOnSurfaceVariant),
              Text(
                '3 Remediated',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.verifiedClean,
                  fontWeight: FontWeight.w500,
                ),
              ),
              const Icon(Icons.arrow_forward,
                  size: 16, color: AppColors.textOnSurfaceVariant),
              Text(
                '1 Regression caught',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.regression,
                  fontWeight: FontWeight.w500,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

// ------------------------------------------------------------------------------
// Step 04 — Request re-test demo
// ------------------------------------------------------------------------------
class _RetestDemo extends StatelessWidget {
  const _RetestDemo({this.onPressed});

  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Text(
            'Patch committed to main',
            style: AppTypography.codeSm.copyWith(
              color: AppColors.textOnSurfaceVariant,
            ),
          ),
        ),
        const SizedBox(width: 8),
        Material(
          color: AppColors.surfaceContainerLowest,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(8),
            side: const BorderSide(color: AppColors.surfaceVariant),
          ),
          child: InkWell(
            onTap: onPressed,
            borderRadius: BorderRadius.circular(8),
            child: Container(
              constraints: const BoxConstraints(minHeight: 44),
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(Icons.refresh, size: 16, color: AppColors.primaryTeal),
                  const SizedBox(width: 6),
                  Text(
                    'Request re-test',
                    style: AppTypography.bodySm.copyWith(
                      fontWeight: FontWeight.w500,
                      color: AppColors.onSurface,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }
}
