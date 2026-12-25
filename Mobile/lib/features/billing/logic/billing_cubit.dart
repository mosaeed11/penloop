// ==============================================================================
// Feature: billing | Layer: logic
// الملف: billing_cubit.dart
//
// Cubit الباقات: جلب الباقات، التبديل بين الشهري والسنوي (خصم ~20%)، وتنفيذ الاشتراك.
// ==============================================================================
import 'package:flutter_bloc/flutter_bloc.dart';

import '../data/models/plan_model.dart';
import '../data/repositories/billing_repository.dart';
import 'billing_state.dart';

class BillingCubit extends Cubit<BillingState> {
  BillingCubit(this._repository) : super(const BillingState());

  final BillingRepository _repository;

  /// جلب الباقات وجدول المقارنة.
  Future<void> load() async {
    emit(state.copyWith(status: BillingStatus.loading, clearError: true));
    try {
      final plans = await _repository.fetchPlans();
      final comparison = await _repository.fetchComparison();
      if (isClosed) return;
      emit(
        state.copyWith(
          status: BillingStatus.loaded,
          plans: plans,
          comparison: comparison,
        ),
      );
    } catch (e) {
      if (isClosed) return;
      emit(
        state.copyWith(
          status: BillingStatus.error,
          errorMessage: 'Unable to load plans. Please try again.',
        ),
      );
    }
  }

  /// التبديل بين الفوترة السنوية والشهرية.
  void setCycle(BillingCycle cycle) {
    if (cycle == state.cycle) return;
    emit(state.copyWith(cycle: cycle));
  }

  void toggleCycle() {
    setCycle(
      state.isAnnual ? BillingCycle.monthly : BillingCycle.annual,
    );
  }

  /// اختيار باقة ثم محاولة الاشتراك بها.
  Future<void> subscribe(PlanModel plan) async {
    if (state.isSubscribing) return;
    emit(
      state.copyWith(
        status: BillingStatus.subscribing,
        selectedPlan: plan,
        clearError: true,
      ),
    );
    // TODO(backend): استدعاء POST /billing/subscribe عبر الـ BillingRepository
    // عند تجهيز الـ API. حالياً نُحاكي نجاحاً محلياً.
    await Future<void>.delayed(const Duration(milliseconds: 350));
    if (isClosed) return;
    emit(
      state.copyWith(
        status: BillingStatus.subscribed,
        subscribedPlanId: plan.id,
      ),
    );
  }

  /// إعادة الحالة إلى Loaded بعد إظهار رسالة النجاح.
  void acknowledgeSubscription() {
    if (state.status != BillingStatus.subscribed) return;
    emit(state.copyWith(status: BillingStatus.loaded, clearSelectedPlan: true));
  }
}
