// ==============================================================================
// ويدجت مشتركة: علامة PenLoop (الاسم + النقطة التركوازية)
// مستخدمة في الهيدر والفوتر لشاشتي Landing و Plans & Pricing.
// ==============================================================================
import 'package:flutter/material.dart';

import '../theme/app_colors.dart';
import '../theme/app_theme.dart';

class PenLoopBrand extends StatelessWidget {
  const PenLoopBrand({
    super.key,
    this.showDot = true,
    this.trackingTight = true,
    this.color,
  });

  /// إظهار النقطة التركوازية بعد الاسم (كما في Stitch).
  final bool showDot;

  /// `tracking-tight` (-0.025em) كما في الهيدر، وبدونها في فوتر الـ Landing.
  final bool trackingTight;

  final Color? color;

  @override
  Widget build(BuildContext context) {
    final TextStyle style = AppTypography.headlineSm.copyWith(
      fontWeight: FontWeight.w700,
      letterSpacing: trackingTight ? -0.45 : -0.18,
      color: color ?? AppColors.textPrimary,
    );

    return Row(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Text('PenLoop', style: style),
        if (showDot) ...[
          const SizedBox(width: 8),
          Container(
            width: 8,
            height: 8,
            decoration: const BoxDecoration(
              color: AppColors.primaryTeal,
              shape: BoxShape.circle,
            ),
          ),
        ],
      ],
    );
  }
}
