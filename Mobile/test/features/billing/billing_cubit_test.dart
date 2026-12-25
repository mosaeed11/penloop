import 'package:flutter_test/flutter_test.dart';
import 'package:penloop_mobile/features/billing/data/models/plan_model.dart';
import 'package:penloop_mobile/features/billing/data/repositories/billing_repository.dart';
import 'package:penloop_mobile/features/billing/logic/billing_cubit.dart';
import 'package:penloop_mobile/features/billing/logic/billing_state.dart';

void main() {
  group('BillingRepository prices (from Stitch reference)', () {
    test('annual prices are 99 / 299 / 799', () async {
      final plans = await const BillingRepository().fetchPlans();
      expect(plans.map((p) => p.annualPrice).toList(), [99, 299, 799]);
    });

    test('monthly prices are 120 / 350 / 899 (from Stitch data attributes)',
        () async {
      final plans = await const BillingRepository().fetchPlans();
      expect(plans.map((p) => p.monthlyPrice).toList(), [120, 350, 899]);
    });

    test('only Advanced is recommended', () async {
      final plans = await const BillingRepository().fetchPlans();
      expect(plans.where((p) => p.isRecommended).map((p) => p.id), ['advanced']);
    });
  });

  group('BillingCubit', () {
    late BillingCubit cubit;

    setUp(() {
      cubit = BillingCubit(const BillingRepository());
    });

    tearDown(() => cubit.close());

    test('load emits Loaded with 3 plans and 5 comparison rows', () async {
      await cubit.load();
      expect(cubit.state.status, BillingStatus.loaded);
      expect(cubit.state.plans, hasLength(3));
      expect(cubit.state.comparison, hasLength(5));
    });

    test('default cycle is annual; toggle switches to monthly and back', () async {
      await cubit.load();
      expect(cubit.state.cycle, BillingCycle.annual);
      cubit.toggleCycle();
      expect(cubit.state.cycle, BillingCycle.monthly);
      cubit.toggleCycle();
      expect(cubit.state.cycle, BillingCycle.annual);
    });

    test('subscribe marks the plan as subscribed', () async {
      await cubit.load();
      final PlanModel advanced =
          cubit.state.plans.firstWhere((p) => p.id == 'advanced');
      await cubit.subscribe(advanced);
      expect(cubit.state.status, BillingStatus.subscribed);
      expect(cubit.state.subscribedPlanId, 'advanced');
      cubit.acknowledgeSubscription();
      expect(cubit.state.status, BillingStatus.loaded);
    });
  });

  group('PlanModel', () {
    test('annual total and savings match Stitch values', () async {
      final plans = await const BillingRepository().fetchPlans();
      final basic = plans.firstWhere((p) => p.id == 'basic');
      final advanced = plans.firstWhere((p) => p.id == 'advanced');
      expect(basic.annualTotal, 1188);
      expect(advanced.annualTotal, 3588);
      expect(basic.annualSavingsPercent, 18);
      expect(advanced.annualSavingsPercent, 15);
    });
  });
}
