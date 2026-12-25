// ==============================================================================
// Feature: billing | Layer: logic
// الملف: billing_state.dart
//
// حالات BillingCubit: Initial / Loading / Loaded / Subscribing / Subscribed / Error.
// ==============================================================================
import 'package:equatable/equatable.dart';

import '../data/models/plan_model.dart';

enum BillingStatus { initial, loading, loaded, subscribing, subscribed, error }

class BillingState extends Equatable {
  const BillingState({
    this.status = BillingStatus.initial,
    this.cycle = BillingCycle.annual,
    this.plans = const [],
    this.comparison = const [],
    this.selectedPlan,
    this.subscribedPlanId,
    this.errorMessage,
  });

  final BillingStatus status;

  /// دورة الفوترة المختارة (الافتراضي: Annual مثل Stitch).
  final BillingCycle cycle;

  final List<PlanModel> plans;
  final List<FeatureComparisonRow> comparison;

  /// الباقة المختارة للاشتراك.
  final PlanModel? selectedPlan;

  /// معرف الباقة التي تم الاشتراك فيها بنجاح.
  final String? subscribedPlanId;

  final String? errorMessage;

  bool get isLoading => status == BillingStatus.loading;
  bool get isSubscribing => status == BillingStatus.subscribing;
  bool get isSubscribed => status == BillingStatus.subscribed;
  bool get isAnnual => cycle == BillingCycle.annual;

  BillingState copyWith({
    BillingStatus? status,
    BillingCycle? cycle,
    List<PlanModel>? plans,
    List<FeatureComparisonRow>? comparison,
    PlanModel? selectedPlan,
    String? subscribedPlanId,
    String? errorMessage,
    bool clearSelectedPlan = false,
    bool clearError = false,
  }) {
    return BillingState(
      status: status ?? this.status,
      cycle: cycle ?? this.cycle,
      plans: plans ?? this.plans,
      comparison: comparison ?? this.comparison,
      selectedPlan: clearSelectedPlan ? null : (selectedPlan ?? this.selectedPlan),
      subscribedPlanId: subscribedPlanId ?? this.subscribedPlanId,
      errorMessage: clearError ? null : (errorMessage ?? this.errorMessage),
    );
  }

  @override
  List<Object?> get props => [
        status,
        cycle,
        plans,
        comparison,
        selectedPlan,
        subscribedPlanId,
        errorMessage,
      ];
}
