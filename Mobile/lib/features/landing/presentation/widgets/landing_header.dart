// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_header.dart
//
// الهيدر العلوي لشاشة Landing (Stitch: Slim Top App Bar 56px + Collapsed Nav):
// - شريط أبيض ثابت: علامة PenLoop + زر القائمة (menu).
// - قائمة منسدلة (Collapsed Nav Drawer) تفتح/تُغلق بالضغط على زر القائمة:
//   How it works / Features / Pricing / Docs + فاصل + Sign In + Get Started.
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_shadows.dart';
import '../../../../core/theme/app_theme.dart';
import '../../../../core/widgets/penloop_brand.dart';

class LandingHeader extends StatefulWidget {
  const LandingHeader({
    super.key,
    required this.onHowItWorks,
    required this.onFeatures,
    required this.onPricing,
    required this.onDocs,
    required this.onSignIn,
    required this.onGetStarted,
  });

  final VoidCallback onHowItWorks;
  final VoidCallback onFeatures;
  final VoidCallback onPricing;
  final VoidCallback onDocs;
  final VoidCallback onSignIn;
  final VoidCallback onGetStarted;

  @override
  State<LandingHeader> createState() => _LandingHeaderState();
}

class _LandingHeaderState extends State<LandingHeader> {
  bool _menuOpen = false;

  void _toggleMenu() => setState(() => _menuOpen = !_menuOpen);

  void _select(VoidCallback action) {
    setState(() => _menuOpen = false);
    action();
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: const BoxDecoration(
        color: AppColors.surfaceContainerLowest,
        boxShadow: AppShadows.sm,
      ),
      child: SafeArea(
        bottom: false,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            // 1. Slim Top App Bar (56px)
            SizedBox(
              height: 56,
              child: Padding(
                padding: const EdgeInsets.only(left: 16, right: 8),
                child: Row(
                  children: [
                    const PenLoopBrand(),
                    const Spacer(),
                    Semantics(
                      button: true,
                      label: 'Toggle navigation menu',
                      child: InkWell(
                        onTap: _toggleMenu,
                        borderRadius: BorderRadius.circular(8),
                        child: SizedBox(
                          width: 44,
                          height: 44,
                          child: Icon(
                            _menuOpen ? Icons.close : Icons.menu,
                            size: 22,
                            color: AppColors.textOnSurfaceVariant,
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            // 2. Collapsed Nav Drawer
            if (_menuOpen)
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 4, 16, 16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    _NavItem(
                      label: 'How it works',
                      onTap: () => _select(widget.onHowItWorks),
                    ),
                    _NavItem(
                      label: 'Features',
                      onTap: () => _select(widget.onFeatures),
                    ),
                    _NavItem(
                      label: 'Pricing',
                      onTap: () => _select(widget.onPricing),
                    ),
                    _NavItem(
                      label: 'Docs',
                      onTap: () => _select(widget.onDocs),
                    ),
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 4),
                      child: Divider(height: 1, thickness: 1),
                    ),
                    _NavItem(
                      label: 'Sign In',
                      onTap: () => _select(widget.onSignIn),
                    ),
                    const SizedBox(height: 4),
                    _GetStartedButton(
                      onTap: () => _select(widget.onGetStarted),
                    ),
                  ],
                ),
              ),
          ],
        ),
      ),
    );
  }
}

class _NavItem extends StatelessWidget {
  const _NavItem({required this.label, required this.onTap});

  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(8),
      child: Container(
        constraints: const BoxConstraints(minHeight: 44),
        alignment: Alignment.centerLeft,
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 8),
        child: Text(
          label,
          style: AppTypography.bodyMd.copyWith(
            color: AppColors.textOnSurfaceVariant,
          ),
        ),
      ),
    );
  }
}

class _GetStartedButton extends StatelessWidget {
  const _GetStartedButton({required this.onTap});

  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: AppColors.primaryTeal,
      borderRadius: BorderRadius.circular(8),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(8),
        child: Container(
          constraints: const BoxConstraints(minHeight: 44),
          alignment: Alignment.center,
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
          child: Text(
            'Get Started',
            style: AppTypography.bodyMd.copyWith(
              fontWeight: FontWeight.w500,
              color: AppColors.onPrimary,
            ),
          ),
        ),
      ),
    );
  }
}
