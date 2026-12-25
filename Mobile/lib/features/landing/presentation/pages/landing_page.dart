// ==============================================================================
// Feature: landing | Layer: presentation
// الملف: pages/landing_page.dart
//
// شاشة 01 Landing (Stitch: PenLoop - Mobile 01 Landing):
// الهيدر + Hero + Regression Monitor + The Reality of Modern Web Risk +
// How PenLoop Works + Tailored Reporting + Specialist Escalation + Final CTA + Footer.
//
// ملاحظة معمارية: الصفحة تقرأ بيانات معاينة Regression Monitor من
// LandingCubit (المُوفَّر عبر BlocProvider في الـ Router)، والتنقل للباقات
// يتم عبر GoRouter.maybeOf(context) حتى تعمل الصفحة أيضاً داخل الاختبارات.
// ==============================================================================
import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';

import '../../../../core/routing/app_router.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../logic/landing_cubit.dart';
import '../../logic/landing_state.dart';
import '../widgets/landing_cta_sections.dart';
import '../widgets/landing_header.dart';
import '../widgets/landing_hero_section.dart';
import '../widgets/landing_how_it_works_section.dart';
import '../widgets/landing_reality_section.dart';
import '../widgets/landing_reporting_section.dart';
import '../widgets/regression_preview_card.dart';

class LandingPage extends StatefulWidget {
  const LandingPage({super.key, this.onOpenPricing});

  /// تجاوز اختياري لسلوك زر Pricing (للاختبارات)؛ افتراضياً يفتح شاشة الباقات.
  final VoidCallback? onOpenPricing;

  @override
  State<LandingPage> createState() => _LandingPageState();
}

class _LandingPageState extends State<LandingPage> {
  final GlobalKey _realityKey = GlobalKey();
  final GlobalKey _howItWorksKey = GlobalKey();
  final GlobalKey _reportingKey = GlobalKey();
  final GlobalKey _ctaKey = GlobalKey();
  final GlobalKey _footerKey = GlobalKey();

  void _scrollTo(GlobalKey key) {
    final BuildContext? target = key.currentContext;
    if (target == null) return;
    Scrollable.ensureVisible(
      target,
      duration: const Duration(milliseconds: 350),
      curve: Curves.easeInOut,
    );
  }

  void _openPricing(BuildContext context) {
    final VoidCallback? override = widget.onOpenPricing;
    if (override != null) {
      override();
      return;
    }
    final GoRouter? router = GoRouter.maybeOf(context);
    router?.push(AppRoutes.plansPricing);
  }

  void _showComingSoon(BuildContext context, String label) {
    final ScaffoldMessengerState messenger = ScaffoldMessenger.of(context);
    messenger
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          behavior: SnackBarBehavior.floating,
          backgroundColor: AppColors.inverseSurface,
          content: Text(
            '$label is coming soon.',
            style: AppTypography.bodySm.copyWith(color: AppColors.inverseOnSurface),
          ),
        ),
      );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.background,
      body: SafeArea(
        bottom: false,
        child: Center(
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 390),
            child: Column(
              children: [
                // 1. Slim Top App Bar (56px) + Collapsed Nav Drawer
                LandingHeader(
                  onHowItWorks: () => _scrollTo(_howItWorksKey),
                  onFeatures: () => _scrollTo(_realityKey),
                  onPricing: () => _openPricing(context),
                  onDocs: () => _scrollTo(_footerKey),
                  onSignIn: () => _showComingSoon(context, 'Sign In'),
                  onGetStarted: () => _scrollTo(_ctaKey),
                ),
                Expanded(
                  child: SingleChildScrollView(
                    key: const ValueKey('landing-scroll-view'),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        Padding(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 16,
                            vertical: 24,
                          ),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              // 2. Hero
                              LandingHeroSection(
                                onGetStarted: () => _scrollTo(_ctaKey),
                                onSeeHowVerificationWorks: () =>
                                    _scrollTo(_howItWorksKey),
                              ),
                              const SizedBox(height: 24),
                              // 3. Regression Monitor Card
                              _RegressionMonitorSlot(
                                onRequestRetest: () => _showComingSoon(
                                  context,
                                  'Re-test request',
                                ),
                              ),
                              const SizedBox(height: 24),
                              // 4. The Reality of Modern Web Risk
                              KeyedSubtree(
                                key: _realityKey,
                                child: const LandingRealitySection(),
                              ),
                              const SizedBox(height: 24),
                              // 5. How PenLoop Works
                              KeyedSubtree(
                                key: _howItWorksKey,
                                child: LandingHowItWorksSection(
                                  onRequestRetest: () => _showComingSoon(
                                    context,
                                    'Re-test request',
                                  ),
                                ),
                              ),
                              const SizedBox(height: 24),
                              // 6. Tailored Reporting
                              KeyedSubtree(
                                key: _reportingKey,
                                child: const LandingReportingSection(),
                              ),
                              const SizedBox(height: 24),
                              // 7. Specialist Escalation Band
                              SpecialistEscalationCard(
                                onRequestExpertReview: () => _showComingSoon(
                                  context,
                                  'Expert review',
                                ),
                              ),
                              const SizedBox(height: 24),
                              // 8. Final CTA Card (teal-tinted)
                              KeyedSubtree(
                                key: _ctaKey,
                                child: LandingFinalCtaCard(
                                  onVerifyDomain: () =>
                                      _showComingSoon(context, 'Domain verification'),
                                  onStartFreeAssessment: () =>
                                      _showComingSoon(context, 'Free assessment'),
                                ),
                              ),
                            ],
                          ),
                        ),
                        // 9. Footer
                        KeyedSubtree(
                          key: _footerKey,
                          child: LandingFooter(
                            onHowItWorks: () => _scrollTo(_howItWorksKey),
                            onRulesOfEngagement: () =>
                                _showComingSoon(context, 'Rules of Engagement'),
                            onPrivacyAndSecurity: () =>
                                _showComingSoon(context, 'Privacy & Security'),
                            onDocumentation: () =>
                                _showComingSoon(context, 'Documentation'),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// يقرأ بيانات معاينة Regression Monitor من الـ LandingCubit.
class _RegressionMonitorSlot extends StatelessWidget {
  const _RegressionMonitorSlot({required this.onRequestRetest});

  final VoidCallback onRequestRetest;

  @override
  Widget build(BuildContext context) {
    return BlocBuilder<LandingCubit, LandingState>(
      buildWhen: (previous, current) =>
          previous.status != current.status || previous.preview != current.preview,
      builder: (context, state) {
        final preview = state.preview;
        if (preview == null) {
          // مساحة مؤقتة بنفس ارتفاع تقديري حتى تكتمل أول قراءة من المستودع.
          return const SizedBox(height: 420);
        }
        return RegressionPreviewCard(
          preview: preview,
          onRequestRetest: onRequestRetest,
        );
      },
    );
  }
}
