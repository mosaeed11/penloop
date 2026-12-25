// ==============================================================================
// Feature: billing | Layer: data
// الملف: models/plan_model.dart
//
// موديل الباقة: id, name (Basic/Advanced/Expert), monthlyPrice, annualPrice,
// features, safetyCeiling.
//
// ملاحظة مهمة: الأسعار هنا مطابقة حرفياً لبيانات Stitch reference
// (penloop_mobile_17_plans_pricing/code.html):
//   Basic         → annual $99   / monthly $120
//   Advanced      → annual $299  / monthly $350
//   Expert/Hybrid → annual $799  / monthly $899
// وهي أيضاً نفس قيم النسخة الويب (penloop_plans_pricing/code.html).
// ==============================================================================
import 'package:equatable/equatable.dart';

/// دورة الفوترة (Annual / Monthly).
enum BillingCycle { annual, monthly }

/// الباقة المعروضة في شاشة Plans & Pricing.
class PlanModel extends Equatable {
  const PlanModel({
    required this.id,
    required this.tierLabel,
    required this.name,
    required this.shortLabel,
    required this.tagline,
    required this.scopeLabel,
    required this.annualPrice,
    required this.monthlyPrice,
    required this.annualNote,
    required this.monthlyNote,
    required this.featuresTitle,
    required this.features,
    required this.ctaLabel,
    this.isRecommended = false,
  });

  /// معرف ثابت: basic | advanced | expert.
  final String id;

  /// شارة الترتيب: Tier 01 / Tier 02 / Tier 03.
  final String tierLabel;

  /// اسم الباقة: Basic / Advanced / Expert / Hybrid.
  final String name;

  /// الاسم المختصر المستخدم في جداول المقارنة: Basic / Advanced / Expert.
  final String shortLabel;

  /// وصف قصير للباقة.
  final String tagline;

  /// وصف النطاق الظاهر أعلى الخصائص: Standard Scope / Continuous Cycle ...
  final String scopeLabel;

  /// السعر الشهري عند الفوترة السنوية (بالدولار).
  final int annualPrice;

  /// السعر الشهري عند الفوترة الشهرية (بالدولار).
  final int monthlyPrice;

  /// ملاحظة السعر السنوي: Billed annually ($1,188/yr).
  final String annualNote;

  /// ملاحظة السعر الشهري: Billed monthly ($120/mo).
  final String monthlyNote;

  /// عنوان قائمة الخصائص.
  final String featuresTitle;

  /// قائمة الخصائص (6 عناصر لكل باقة).
  final List<String> features;

  /// نص زر الاختيار: Select Basic Plan ...
  final String ctaLabel;

  /// هل الباقة هي الموصى بها (Advanced)؟
  final bool isRecommended;

  /// السعر الشهري حسب دورة الفوترة المختارة.
  int priceFor(BillingCycle cycle) =>
      cycle == BillingCycle.annual ? annualPrice : monthlyPrice;

  /// ملاحظة السعر حسب دورة الفوترة المختارة.
  String noteFor(BillingCycle cycle) =>
      cycle == BillingCycle.annual ? annualNote : monthlyNote;

  /// سعر الفوترة السنوية الإجمالي للسنة (السعر الشهري × 12).
  int get annualTotal => annualPrice * 12;

  /// التوفير السنوي مقابل الفوترة الشهرية (نسبة مئوية).
  int get annualSavingsPercent {
    if (monthlyPrice == 0) return 0;
    return (((monthlyPrice - annualPrice) / monthlyPrice) * 100).round();
  }

  @override
  List<Object?> get props => [
        id,
        tierLabel,
        name,
        shortLabel,
        tagline,
        scopeLabel,
        annualPrice,
        monthlyPrice,
        annualNote,
        monthlyNote,
        featuresTitle,
        features,
        ctaLabel,
        isRecommended,
      ];
}

/// صف في جدول المقارنة (Comprehensive Feature Breakdown).
class FeatureComparisonRow extends Equatable {
  const FeatureComparisonRow({
    required this.feature,
    required this.subtitle,
    required this.basic,
    required this.advanced,
    required this.expert,
    this.basicHighlighted = false,
    this.advancedHighlighted = false,
    this.expertHighlighted = false,
    this.basicMuted = false,
    this.advancedMuted = false,
    this.expertMuted = false,
  });

  /// اسم الميزة (مثال: Target Ownership Verification).
  final String feature;

  /// وصف فرعي للميزة (مثال: DNS TXT / Well-Known Token).
  final String subtitle;

  final String basic;
  final String advanced;
  final String expert;

  final bool basicHighlighted;
  final bool advancedHighlighted;
  final bool expertHighlighted;

  final bool basicMuted;
  final bool advancedMuted;
  final bool expertMuted;

  @override
  List<Object?> get props => [
        feature,
        subtitle,
        basic,
        advanced,
        expert,
        basicHighlighted,
        advancedHighlighted,
        expertHighlighted,
        basicMuted,
        advancedMuted,
        expertMuted,
      ];
}
