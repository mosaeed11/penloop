// ==============================================================================
// Feature: billing | Layer: presentation
// الملف: pages/plans_pricing_page.dart
//
// شاشة 17 Plans & Pricing (Stitch: PenLoop - Mobile 17 Plans & Pricing):
// الهيدر (Back + Home / Pricing) + عنوان الصفحة + مفتاح Annual/Monthly +
// الباقات الثلاث (Basic $99 / Advanced $299 / Expert $799 — سنوي) +
// Deterministic Rules of Engagement + Comprehensive Feature Breakdown +
// Methodology + Footer.
//
// الأسعار الشهرية مأخوذة حرفياً من بيانات Stitch reference (وليست مُخترعة):
//   Basic $120 / Advanced $350 / Expert $899.
// ==============================================================================
import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';

import '../../../../core/routing/app_router.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import '../../data/models/plan_model.dart';
import '../../logic/billing_cubit.dart';
import '../../logic/billing_state.dart';
import '../widgets/billing_header.dart';
import '../widgets/billing_sections.dart';
import '../widgets/billing_toggle.dart';
import '../widgets/plan_card.dart';

class PlansPricingPage extends StatelessWidget {
  const PlansPricingPage({super.key});

  void _goBack(BuildContext context) {
    final GoRouter? router = GoRouter.maybeOf(context);
    if (router == null) return;
    if (router.canPop()) {
      router.pop();
    } else {
      router.go(AppRoutes.landing);
    }
  }

  void _goHome(BuildContext context) {
    GoRouter.maybeOf(context)?.go(AppRoutes.landing);
  }

  void _showComingSoon(BuildContext context, String label) {
    ScaffoldMessenger.of(context)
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
                BillingHeader(
                  onBack: () => _goBack(context),
                  onHome: () => _goHome(context),
                ),
                Expanded(
                  child: BlocConsumer<BillingCubit, BillingState>(
                    listenWhen: (previous, current) =>
                        previous.status != BillingStatus.subscribed &&
                        current.status == BillingStatus.subscribed,
                    listener: (context, state) {
                      final PlanModel? plan = state.selectedPlan;
                      if (plan != null) {
                        ScaffoldMessenger.of(context)
                          ..hideCurrentSnackBar()
                          ..showSnackBar(
                            SnackBar(
                              behavior: SnackBarBehavior.floating,
                              backgroundColor: AppColors.inverseSurface,
                              content: Text(
                                '${plan.name} plan selected — checkout will be '
                                'connected to the billing API.',
                                style: AppTypography.bodySm.copyWith(
                                  color: AppColors.inverseOnSurface,
                                ),
                              ),
                            ),
                          );
                      }
                      context.read<BillingCubit>().acknowledgeSubscription();
                    },
                    builder: (context, state) {
                      if (state.status == BillingStatus.initial ||
                          state.status == BillingStatus.loading) {
                        return const Center(
                          child: CircularProgressIndicator(
                            color: AppColors.primaryTeal,
                          ),
                        );
                      }
                      if (state.status == BillingStatus.error) {
                        return _ErrorView(
                          message: state.errorMessage ??
                              'Unable to load plans. Please try again.',
                          onRetry: () => context.read<BillingCubit>().load(),
                        );
                      }
                      return _PricingContent(
                        state: state,
                        onShowComingSoon: (label) =>
                            _showComingSoon(context, label),
                      );
                    },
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

class _PricingContent extends StatelessWidget {
  const _PricingContent({
    required this.state,
    required this.onShowComingSoon,
  });

  final BillingState state;
  final void Function(String label) onShowComingSoon;

  @override
  Widget build(BuildContext context) {
    final BillingCubit cubit = context.read<BillingCubit>();

    return SingleChildScrollView(
      key: const ValueKey('pricing-scroll-view'),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 24),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // 2. Page Heading Block
                const _PageHeading(),
                const SizedBox(height: 24),
                // 3. Billing Toggle
                BillingToggle(
                  cycle: state.cycle,
                  onChanged: cubit.setCycle,
                ),
                const SizedBox(height: 24),
                // 4-6. Pricing Cards
                for (int i = 0; i < state.plans.length; i++) ...[
                  if (i > 0) const SizedBox(height: 24),
                  PlanCard(
                    plan: state.plans[i],
                    cycle: state.cycle,
                    isSubscribing:
                        state.isSubscribing && state.selectedPlan?.id == state.plans[i].id,
                    isSubscribed: state.subscribedPlanId == state.plans[i].id,
                    onSelect: () => cubit.subscribe(state.plans[i]),
                  ),
                ],
                const SizedBox(height: 24),
                // 7. Deterministic Rules of Engagement
                const RulesOfEngagementCard(),
                const SizedBox(height: 24),
                // 8. Comprehensive Feature Breakdown
                FeatureBreakdownSection(rows: state.comparison),
                const SizedBox(height: 24),
                // 9. Methodology Note Card
                const MethodologyCard(),
              ],
            ),
          ),
          // 10. Footer
          BillingFooter(
            onHowItWorks: () => onShowComingSoon('How it Works'),
            onRulesOfEngagement: () => onShowComingSoon('Rules of Engagement'),
            onPrivacyAndSecurity: () => onShowComingSoon('Privacy & Security'),
            onDocumentation: () => onShowComingSoon('Documentation'),
          ),
        ],
      ),
    );
  }
}

class _PageHeading extends StatelessWidget {
  const _PageHeading();

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
          decoration: BoxDecoration(
            color: AppColors.primaryFixed.withValues(alpha: 0.60),
            borderRadius: BorderRadius.circular(999),
          ),
          child: Text(
            'AUTHORIZED VERIFICATION MATRIX',
            style: AppTypography.codeSm.copyWith(
              color: AppColors.onPrimaryFixedVariant,
              letterSpacing: 0.6,
            ),
          ),
        ),
        const SizedBox(height: 12),
        Text(
          'Plans & Transparent Pricing',
          style: AppTypography.headlineLgMobile.copyWith(
            fontWeight: FontWeight.w700,
            letterSpacing: -0.6,
            color: AppColors.onSurface,
          ),
        ),
        const SizedBox(height: 12),
        Text(
          'Predictable periodic security testing tailored to web applications of all '
          'scales. No automated fixes, no artificial noise—just verified results.',
          style: AppTypography.bodyMd.copyWith(
            color: AppColors.textOnSurfaceVariant,
          ),
        ),
      ],
    );
  }
}

class _ErrorView extends StatelessWidget {
  const _ErrorView({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.error_outline, size: 40, color: AppColors.critical),
            const SizedBox(height: 12),
            Text(
              message,
              textAlign: TextAlign.center,
              style: AppTypography.bodyMd.copyWith(
                color: AppColors.textOnSurfaceVariant,
              ),
            ),
            const SizedBox(height: 16),
            OutlinedButton(
              onPressed: onRetry,
              child: const Text('Try again'),
            ),
          ],
        ),
      ),
    );
  }
}
