// ==============================================================================
// ويدجت مشتركة: الأزرار الأساسية والثانوية (Primary Teal / Secondary White)
// - AppButton.primary: خلفية #0D9488 ونص أبيض (Hover: #0B655E / Active: #0F766E)
// - AppButton.secondary: خلفية بيضاء مع border #E2E8F0 ونص #0F172A
// - AppButton.ghost: نص فقط بلون Teal (مثل "See how verification works")
// الأبعاد من DESIGN.md: radius 8px، padding أفقي 20px، ارتفاع أدنى 48px.
// ==============================================================================
import 'package:flutter/material.dart';

import '../theme/app_colors.dart';
import '../theme/app_theme.dart';

enum AppButtonVariant { primary, secondary, ghost }

class AppButton extends StatelessWidget {
  const AppButton({
    super.key,
    required this.label,
    this.onPressed,
    this.icon,
    this.trailingIcon,
    this.isLoading = false,
    this.expanded = true,
    this.variant = AppButtonVariant.primary,
    this.borderColor,
    this.minHeight = 48,
    this.textColor,
  });

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final IconData? trailingIcon;
  final bool isLoading;
  final bool expanded;
  final AppButtonVariant variant;
  final Color? borderColor;
  final double minHeight;
  final Color? textColor;

  bool get _enabled => onPressed != null && !isLoading;

  @override
  Widget build(BuildContext context) {
    final Color foreground;
    final Color background;
    final Color? border;

    switch (variant) {
      case AppButtonVariant.primary:
        foreground = textColor ?? AppColors.onPrimary;
        background = AppColors.primaryTeal;
        border = null;
      case AppButtonVariant.secondary:
        foreground = textColor ?? AppColors.textPrimary;
        background = AppColors.surface;
        border = borderColor ?? AppColors.border;
      case AppButtonVariant.ghost:
        foreground = textColor ?? AppColors.primaryTeal;
        background = Colors.transparent;
        border = null;
    }

    final Widget content = Row(
      mainAxisSize: expanded ? MainAxisSize.max : MainAxisSize.min,
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        if (isLoading)
          SizedBox(
            width: 18,
            height: 18,
            child: CircularProgressIndicator(
              strokeWidth: 2,
              valueColor: AlwaysStoppedAnimation<Color>(foreground),
            ),
          )
        else ...[
          if (icon != null) ...[
            Icon(icon, size: 18, color: foreground),
            const SizedBox(width: 8),
          ],
          Flexible(
            child: Text(
              label,
              textAlign: TextAlign.center,
              style: AppTypography.bodyMd.copyWith(
                fontWeight: FontWeight.w500,
                color: foreground,
              ),
            ),
          ),
          if (trailingIcon != null) ...[
            const SizedBox(width: 8),
            Icon(trailingIcon, size: 18, color: foreground),
          ],
        ],
      ],
    );

    final BorderRadius radius = BorderRadius.circular(8);

    Widget button;
    if (variant == AppButtonVariant.primary) {
      button = ElevatedButton(
        onPressed: _enabled ? onPressed : null,
        style: ElevatedButton.styleFrom(
          backgroundColor: background,
          foregroundColor: foreground,
          disabledBackgroundColor: AppColors.primaryTeal.withValues(alpha: 0.5),
          disabledForegroundColor: AppColors.onPrimary,
          elevation: 0,
          shadowColor: Colors.transparent,
          minimumSize: Size(0, minHeight),
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          shape: RoundedRectangleBorder(borderRadius: radius),
          overlayColor: AppColors.onPrimary.withValues(alpha: 0.12),
        ),
        child: content,
      );
    } else if (variant == AppButtonVariant.secondary) {
      button = OutlinedButton(
        onPressed: _enabled ? onPressed : null,
        style: OutlinedButton.styleFrom(
          backgroundColor: background,
          foregroundColor: foreground,
          minimumSize: Size(0, minHeight),
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          side: BorderSide(color: border ?? AppColors.border),
          shape: RoundedRectangleBorder(borderRadius: radius),
          overlayColor: AppColors.textPrimary.withValues(alpha: 0.04),
        ),
        child: content,
      );
    } else {
      button = TextButton(
        onPressed: _enabled ? onPressed : null,
        style: TextButton.styleFrom(
          foregroundColor: foreground,
          minimumSize: Size(0, minHeight),
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          shape: RoundedRectangleBorder(borderRadius: radius),
          overlayColor: AppColors.primaryTeal.withValues(alpha: 0.08),
        ),
        child: content,
      );
    }

    if (expanded) {
      return SizedBox(width: double.infinity, child: button);
    }
    return button;
  }
}
