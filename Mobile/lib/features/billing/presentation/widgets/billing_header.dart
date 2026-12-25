// ==============================================================================
// Feature: billing | Layer: presentation
// الملف: widgets/billing_header.dart
//
// الهيدر العلوي لشاشة Plans & Pricing (Stitch: Mobile 17):
// - زر رجوع (arrow_back) + Breadcrumb: Home / Pricing
// - علامة PenLoop على اليمين
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_shadows.dart';
import '../../../../core/theme/app_theme.dart';
import '../../../../core/widgets/penloop_brand.dart';

class BillingHeader extends StatelessWidget {
  const BillingHeader({super.key, this.onBack, this.onHome});

  /// زر الرجوع (arrow_back).
  final VoidCallback? onBack;

  /// الضغط على "Home" في الـ Breadcrumb.
  final VoidCallback? onHome;

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: const BoxDecoration(
        color: AppColors.surfaceContainerLowest,
        boxShadow: AppShadows.sm,
      ),
      child: SafeArea(
        bottom: false,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: 56),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
            child: Row(
              children: [
                // Back button
                Semantics(
                  button: true,
                  label: 'Back',
                  child: InkWell(
                    onTap: onBack,
                    borderRadius: BorderRadius.circular(8),
                    child: const SizedBox(
                      width: 44,
                      height: 44,
                      child: Icon(
                        Icons.arrow_back,
                        size: 20,
                        color: AppColors.textOnSurfaceVariant,
                      ),
                    ),
                  ),
                ),
                const SizedBox(width: 0),
                Expanded(
                  child: Row(
                    children: [
                      Flexible(
                        child: GestureDetector(
                          onTap: onHome,
                          child: Text(
                            'Home',
                            style: AppTypography.bodySm.copyWith(
                              color: AppColors.textOnSurfaceVariant,
                              height: 20 / 13,
                            ),
                          ),
                        ),
                      ),
                      Text(
                        ' / ',
                        style: AppTypography.bodySm.copyWith(
                          color: AppColors.textOnSurfaceVariant,
                          height: 20 / 13,
                        ),
                      ),
                      Text(
                        'Pricing',
                        style: AppTypography.bodySm.copyWith(
                          color: AppColors.onSurface,
                          fontWeight: FontWeight.w500,
                          height: 20 / 13,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 8),
                const PenLoopBrand(),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
