// ==============================================================================
// ألوان نظام التصميم (Calm Security Architecture - من ملف DESIGN.md)
// يمكن لأي مطور استدعاء الألوان مباشرة مثل: AppColors.primaryTeal
// ==============================================================================
import 'package:flutter/material.dart';

class AppColors {
  AppColors._();

  // Foundations & Canvas
  static const Color background = Color(0xFFF8FAFC);
  static const Color surface = Color(0xFFFFFFFF);
  static const Color surfaceContainerLowest = Color(0xFFFFFFFF);
  static const Color surfaceLow = Color(0xFFF2F4F6);
  static const Color surfaceContainer = Color(0xFFECEEF0);
  static const Color surfaceContainerHigh = Color(0xFFE6E8EA);
  static const Color surfaceContainerHighest = Color(0xFFE0E3E5);
  static const Color surfaceDim = Color(0xFFD8DADC);
  static const Color border = Color(0xFFE2E8F0);
  static const Color borderHover = Color(0xFFCBD5E1);
  static const Color outline = Color(0xFF6D7A77);
  static const Color outlineVariant = Color(0xFFBCC9C6);
  static const Color scrim = Color(0x400F172A);

  // Text
  static const Color textPrimary = Color(0xFF0F172A);
  static const Color textSecondary = Color(0xFF64748B);
  static const Color textOnSurfaceVariant = Color(0xFF3D4947);

  // Accent & Primary (Teal)
  static const Color primaryTeal = Color(0xFF0D9488);
  static const Color primaryHover = Color(0xFF0B655E);
  static const Color primaryActive = Color(0xFF0F766E);
  static const Color primaryContainer = Color(0xFF008378);
  static const Color onPrimaryContainer = Color(0xFFF4FFFC);
  static const Color primaryWash = Color(0xFFF0FDFA);
  static const Color onPrimary = Color(0xFFFFFFFF);

  // Secondary & Tertiary
  static const Color secondary = Color(0xFF006A63);
  static const Color secondaryContainer = Color(0xFF99EFE5);
  static const Color onSecondaryContainer = Color(0xFF006F67);
  static const Color tertiary = Color(0xFF545C72);
  static const Color tertiaryFixed = Color(0xFFDAE2FD);

  // Vulnerability Severity & State Tokens
  static const Color critical = Color(0xFFE11D48);
  static const Color criticalSoft = Color(0xFFFFF1F2);
  static const Color criticalBorder = Color(0xFFFFE4E6);

  static const Color high = Color(0xFFEA580C);
  static const Color highSoft = Color(0xFFFFF7ED);
  static const Color highBorder = Color(0xFFFFEDD5);

  static const Color medium = Color(0xFFD97706);
  static const Color mediumSoft = Color(0xFFFFFBEB);
  static const Color mediumBorder = Color(0xFFFEF3C7);

  static const Color low = Color(0xFF2563EB);
  static const Color lowSoft = Color(0xFFEFF6FF);
  static const Color lowBorder = Color(0xFFDBEAFE);

  static const Color verifiedClean = Color(0xFF059669);
  static const Color verifiedCleanSoft = Color(0xFFECFDF5);
  static const Color verifiedCleanBorder = Color(0xFFD1FAE5);

  static const Color regression = Color(0xFF9333EA);
  static const Color regressionSoft = Color(0xFFFAF5FF);
  static const Color regressionBorder = Color(0xFFF3E8FF);

  // Inverse & Fixed Tokens (من Stitch / DESIGN.md - للكروت الداكنة والشارات)
  static const Color onSurface = Color(0xFF191C1E);
  static const Color surfaceVariant = Color(0xFFE0E3E5);
  static const Color inverseSurface = Color(0xFF2D3133);
  static const Color inverseOnSurface = Color(0xFFEFF1F3);
  static const Color inversePrimary = Color(0xFF6BD8CB);
  static const Color primaryFixed = Color(0xFF89F5E7);
  static const Color primaryFixedDim = Color(0xFF6BD8CB);
  static const Color onPrimaryFixed = Color(0xFF00201D);
  static const Color onPrimaryFixedVariant = Color(0xFF005049);
  static const Color secondaryFixed = Color(0xFF9CF2E8);
  static const Color secondaryFixedDim = Color(0xFF80D5CB);
  static const Color onSecondaryFixed = Color(0xFF00201D);
  static const Color onSecondaryFixedVariant = Color(0xFF00504A);
  static const Color tertiaryFixedDim = Color(0xFFBEC6E0);
  static const Color onTertiaryFixed = Color(0xFF131B2E);
  static const Color onTertiaryFixedVariant = Color(0xFF3F465C);
  static const Color tertiaryContainer = Color(0xFF6C748B);
  static const Color onTertiaryContainer = Color(0xFFFEFCFF);

  // Error
  static const Color error = Color(0xFFBA1A1A);
  static const Color errorContainer = Color(0xFFFFDAD6);
  static const Color onErrorContainer = Color(0xFF93000A);
}
