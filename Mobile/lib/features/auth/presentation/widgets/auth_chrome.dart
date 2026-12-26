// ==============================================================================
// Feature: auth | Layer: presentation
// الملف: widgets/auth_chrome.dart
//
// ويدجت الهيكل المحيط بشاشة المصادقة (Top App Bar, Hero Header, Mode Toggle,
// Trust & Compliance Badges, Footer) مطابقة لتصميم Stitch (Mobile 02).
// ==============================================================================
import 'package:flutter/material.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';

enum AuthMode { signUp, logIn }

class AuthHeroHeader extends StatelessWidget {
  final AuthMode mode;
  final VoidCallback? onDocsTap;

  const AuthHeroHeader({
    super.key,
    required this.mode,
    this.onDocsTap,
  });

  @override
  Widget build(BuildContext context) {
    final isSignUp = mode == AuthMode.signUp;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        InkWell(
          onTap: onDocsTap,
          borderRadius: BorderRadius.circular(6),
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: 44),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  'AUTH TIER 1  /  DOCUMENTATION',
                  style: AppTypography.codeSm.copyWith(
                    color: AppColors.textOnSurfaceVariant,
                    letterSpacing: 0.9,
                  ),
                ),
                const SizedBox(width: 6),
                const Icon(
                  Icons.north_east,
                  size: 14,
                  color: AppColors.textOnSurfaceVariant,
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: 16),
        Row(
          children: [
            Container(
              width: 32,
              height: 32,
              decoration: BoxDecoration(
                color: AppColors.secondaryContainer,
                borderRadius: BorderRadius.circular(8),
              ),
              child: const Icon(
                Icons.verified_user_outlined,
                size: 18,
                color: Color(0xFF00201D),
              ),
            ),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                'VERIFIED IDENTITY GATEWAY',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.primaryTeal,
                  fontWeight: FontWeight.w600,
                  letterSpacing: 1.1,
                ),
              ),
            ),
          ],
        ),
        const SizedBox(height: 10),
        Text(
          isSignUp ? 'Create your PenLoop account' : 'Sign in to PenLoop',
          style: AppTypography.headlineLg,
        ),
        const SizedBox(height: 8),
        Text(
          isSignUp
              ? 'Authorized security assessment requires explicit verified credentials.'
              : 'Access continuous vulnerability findings and real-time verification logs.',
          style: AppTypography.bodyMd.copyWith(
            color: AppColors.textOnSurfaceVariant,
          ),
        ),
      ],
    );
  }
}

class AuthModeToggle extends StatelessWidget {
  final AuthMode mode;
  final ValueChanged<AuthMode> onChanged;

  const AuthModeToggle({
    super.key,
    required this.mode,
    required this.onChanged,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: AppColors.surfaceLow,
        borderRadius: BorderRadius.circular(999),
        border: Border.all(color: AppColors.border),
      ),
      child: Row(
        children: [
          Expanded(
            child: _SegmentButton(
              label: 'Sign Up',
              selected: mode == AuthMode.signUp,
              onTap: () => onChanged(AuthMode.signUp),
            ),
          ),
          const SizedBox(width: 4),
          Expanded(
            child: _SegmentButton(
              label: 'Log In',
              selected: mode == AuthMode.logIn,
              onTap: () => onChanged(AuthMode.logIn),
            ),
          ),
        ],
      ),
    );
  }
}

class _SegmentButton extends StatelessWidget {
  final String label;
  final bool selected;
  final VoidCallback onTap;

  const _SegmentButton({
    required this.label,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Material(
      color: selected ? AppColors.primaryTeal : Colors.transparent,
      borderRadius: BorderRadius.circular(999),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(999),
        child: Container(
          constraints: const BoxConstraints(minHeight: 44),
          alignment: Alignment.center,
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
          child: Text(
            label,
            style: AppTypography.bodySm.copyWith(
              color: selected
                  ? AppColors.onPrimary
                  : AppColors.textOnSurfaceVariant,
              fontWeight: selected ? FontWeight.w600 : FontWeight.w500,
            ),
          ),
        ),
      ),
    );
  }
}

class AuthTrustBadges extends StatelessWidget {
  const AuthTrustBadges({super.key});

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          decoration: BoxDecoration(
            color: AppColors.surfaceLow,
            borderRadius: BorderRadius.circular(8),
            border: Border.all(color: AppColors.border),
          ),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Padding(
                padding: EdgeInsets.only(top: 2),
                child: Icon(
                  Icons.verified,
                  size: 18,
                  color: AppColors.primaryTeal,
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Text(
                  'Strict zero-unauthorized scanning guarantee. All requests are cryptographically audited and signed.',
                  style: AppTypography.bodySm.copyWith(
                    color: AppColors.textOnSurfaceVariant,
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        Container(
          width: double.infinity,
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(8),
            border: Border.all(color: AppColors.border),
          ),
          child: Wrap(
            alignment: WrapAlignment.center,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: 10,
            runSpacing: 6,
            children: [
              Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(
                    Icons.shield_outlined,
                    size: 14,
                    color: AppColors.primaryTeal,
                  ),
                  const SizedBox(width: 4),
                  Text(
                    'SOC 2 Type II Certified',
                    style: AppTypography.codeSm.copyWith(
                      color: AppColors.textOnSurfaceVariant,
                    ),
                  ),
                ],
              ),
              Text(
                '|',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.outlineVariant,
                ),
              ),
              Text(
                'Mutual TLS 1.3',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
              Text(
                '|',
                style: AppTypography.codeSm.copyWith(
                  color: AppColors.outlineVariant,
                ),
              ),
              Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(
                    Icons.dns_outlined,
                    size: 14,
                    color: AppColors.primaryTeal,
                  ),
                  const SizedBox(width: 4),
                  Text(
                    'DNSSEC Enforced',
                    style: AppTypography.codeSm.copyWith(
                      color: AppColors.textOnSurfaceVariant,
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class AuthFooter extends StatelessWidget {
  final ValueChanged<String>? onLinkTap;

  const AuthFooter({super.key, this.onLinkTap});

  static const _links = [
    'How it Works',
    'Rules of Engagement',
    'Privacy & Security',
    'Documentation',
  ];

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      color: AppColors.surfaceLow,
      padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 32),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                'PenLoop',
                style: AppTypography.headlineSm.copyWith(
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(width: 6),
              Container(
                width: 8,
                height: 8,
                decoration: const BoxDecoration(
                  color: AppColors.primaryTeal,
                  shape: BoxShape.circle,
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Wrap(
            spacing: 16,
            runSpacing: 4,
            children: _links
                .map(
                  (label) => InkWell(
                    onTap: () => onLinkTap?.call(label),
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(minHeight: 40),
                      child: Align(
                        widthFactor: 1,
                        alignment: Alignment.centerLeft,
                        child: Text(
                          label,
                          style: AppTypography.bodySm.copyWith(
                            color: AppColors.textOnSurfaceVariant,
                          ),
                        ),
                      ),
                    ),
                  ),
                )
                .toList(),
          ),
          const SizedBox(height: 12),
          Text(
            '© 2025 PenLoop Security Inc. Continuous verification without noise.',
            style: AppTypography.bodySm.copyWith(color: AppColors.outline),
          ),
          const SizedBox(height: 14),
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
                  color: AppColors.textOnSurfaceVariant,
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
