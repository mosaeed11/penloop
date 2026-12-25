// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: widgets/landing_primitives.dart
//
// عناصر تصميم مشتركة داخل شاشة Landing فقط:
// - LandingSectionHeading: Eyebrow (code-sm) + عنوان (headline-lg-mobile bold) + وصف
// - LandingIconBox: مربع 36x36 بخلفية primary-fixed وأيقونة 20px
// - LandingCard: كارت أبيض بحدود surface-variant وظل خفيف (Stitch card)
// - LandingCheckItem: سطر فيه أيقونة check + نص
// - LandingEyebrow: نص code-sm uppercase بلون Teal
// ==============================================================================
import 'package:flutter/material.dart';

import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_shadows.dart';
import '../../../../core/theme/app_theme.dart';

/// نص صغير Mono uppercase بلون Teal (Eyebrow / Label).
class LandingEyebrow extends StatelessWidget {
  const LandingEyebrow(this.text, {super.key, this.color});

  final String text;
  final Color? color;

  @override
  Widget build(BuildContext context) {
    return Text(
      text,
      style: AppTypography.codeSm.copyWith(
        color: color ?? AppColors.primaryTeal,
        letterSpacing: 0.6,
        height: 18 / 12,
      ),
    );
  }
}

/// عنوان قسم: Eyebrow + H2 + وصف.
class LandingSectionHeading extends StatelessWidget {
  const LandingSectionHeading({
    super.key,
    required this.eyebrow,
    required this.title,
    required this.body,
  });

  final String eyebrow;
  final String title;
  final String body;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        LandingEyebrow(eyebrow),
        const SizedBox(height: 4),
        Text(
          title,
          style: AppTypography.headlineLgMobile.copyWith(
            fontWeight: FontWeight.w700,
            letterSpacing: -0.6,
            color: AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 4),
        Text(
          body,
          style: AppTypography.bodyMd.copyWith(color: AppColors.textOnSurfaceVariant),
        ),
      ],
    );
  }
}

/// مربع أيقونة 36x36 بزوايا 8px.
class LandingIconBox extends StatelessWidget {
  const LandingIconBox({
    super.key,
    required this.icon,
    this.background = AppColors.primaryFixed,
    this.foreground = AppColors.onPrimaryFixedVariant,
  });

  final IconData icon;
  final Color background;
  final Color foreground;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: 36,
      height: 36,
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(8),
      ),
      alignment: Alignment.center,
      child: Icon(icon, size: 20, color: foreground),
    );
  }
}

/// كارت أبيض بحدود surface-variant وظل خفيف.
class LandingCard extends StatelessWidget {
  const LandingCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(16),
  });

  final Widget child;
  final EdgeInsetsGeometry padding;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: padding,
      decoration: BoxDecoration(
        color: AppColors.surfaceContainerLowest,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.surfaceVariant),
        boxShadow: AppShadows.sm,
      ),
      child: child,
    );
  }
}

/// سطر قائمة تحقق: أيقونة check بلون Teal + نص body-sm.
class LandingCheckItem extends StatelessWidget {
  const LandingCheckItem(this.text, {super.key, this.textColor});

  final String text;
  final Color? textColor;

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Padding(
          padding: EdgeInsets.only(top: 2),
          child: Icon(Icons.check, size: 16, color: AppColors.primaryTeal),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: Text(
            text,
            style: AppTypography.bodySm.copyWith(
              color: textColor ?? AppColors.textPrimary,
              height: 20 / 13,
            ),
          ),
        ),
      ],
    );
  }
}
