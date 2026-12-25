// ==============================================================================
// موجه الشاشات المركزي (GoRouter)
// - تعريف مسارات الشاشات الـ 17 (Routes & Paths) - الحالي: Landing + Plans & Pricing
// - التحقق من حالة تسجيل الدخول (Redirect Guard) - يُضاف لاحقاً مع AuthCubit
// - تمرير الـ Parameters بين الشاشات (مثل websiteId, scanId, findingId)
// ==============================================================================
import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';

import '../../features/billing/logic/billing_cubit.dart';
import '../../features/billing/presentation/pages/plans_pricing_page.dart';
import '../../features/landing/logic/landing_cubit.dart';
import '../../features/landing/presentation/pages/landing_page.dart';
import '../di/injection_container.dart';

/// مسارات التطبيق (Paths).
class AppRoutes {
  AppRoutes._();

  static const String landing = '/';
  static const String plansPricing = '/plans-pricing';

  // مسارات الشاشات القادمة (تُفعّل عند تنفيذ فيتشراتها):
  // static const String auth = '/auth';
  // static const String websites = '/websites';
  // static const String scans = '/scans';
  // static const String findings = '/findings';
  // static const String reports = '/reports';
  // static const String expertReview = '/expert-review';
  // static const String account = '/account';
}

/// أسماء المسارات (Route Names).
class AppRouteNames {
  AppRouteNames._();

  static const String landing = 'landing';
  static const String plansPricing = 'plans-pricing';
}

class AppRouter {
  AppRouter._();

  /// إنشاء الـ GoRouter مع ربط الـ Cubits من الـ DI.
  static GoRouter create() {
    return GoRouter(
      initialLocation: AppRoutes.landing,
      routes: [
        GoRoute(
          path: AppRoutes.landing,
          name: AppRouteNames.landing,
          pageBuilder: (context, state) => MaterialPage<void>(
            key: state.pageKey,
            child: BlocProvider<LandingCubit>(
              create: (_) => sl<LandingCubit>()..load(),
              child: const LandingPage(),
            ),
          ),
        ),
        GoRoute(
          path: AppRoutes.plansPricing,
          name: AppRouteNames.plansPricing,
          pageBuilder: (context, state) => MaterialPage<void>(
            key: state.pageKey,
            child: BlocProvider<BillingCubit>(
              create: (_) => sl<BillingCubit>()..load(),
              child: const PlansPricingPage(),
            ),
          ),
        ),
      ],
    );
  }
}
