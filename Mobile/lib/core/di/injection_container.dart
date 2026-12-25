// ==============================================================================
// حقن التبعيات (Dependency Injection باستخدام GetIt)
// - تسجيل خدمات Core (ApiClient, SecureStorageService) - تُضاف عند تنفيذها
// - تسجيل Repositories و Cubits لكل Feature (كل مطور يضيف دالة منفصلة هنا)
// ==============================================================================
import 'package:get_it/get_it.dart';

import '../../features/billing/data/repositories/billing_repository.dart';
import '../../features/billing/logic/billing_cubit.dart';
import '../../features/landing/data/repositories/landing_repository.dart';
import '../../features/landing/logic/landing_cubit.dart';

/// النسخة المشتركة من GetIt.
final GetIt sl = GetIt.instance;

/// تهيئة كل التبعيات المسجلة.
Future<void> setupDependencies() async {
  await _initLanding();
  await _initBilling();
}

/// فيتشر Landing.
Future<void> _initLanding() async {
  sl
    ..registerLazySingleton<LandingRepository>(() => const LandingRepository())
    ..registerFactory<LandingCubit>(() => LandingCubit(sl<LandingRepository>()));
}

/// فيتشر Billing.
Future<void> _initBilling() async {
  sl
    ..registerLazySingleton<BillingRepository>(() => const BillingRepository())
    ..registerFactory<BillingCubit>(() => BillingCubit(sl<BillingRepository>()));
}
