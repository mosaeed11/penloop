import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:penloop_mobile/features/billing/data/repositories/billing_repository.dart';
import 'package:penloop_mobile/features/billing/logic/billing_cubit.dart';
import 'package:penloop_mobile/features/billing/presentation/pages/plans_pricing_page.dart';

import '../../helpers/pump_helpers.dart';

Widget _buildPricing() {
  return BlocProvider<BillingCubit>(
    create: (_) => BillingCubit(const BillingRepository())..load(),
    child: const PlansPricingPage(),
  );
}

void main() {
  testWidgets('Pricing renders heading, toggle and three plans with annual prices',
      (tester) async {
    await pumpPenloopWidget(tester, _buildPricing());
    await tester.pump();

    expect(find.text('Plans & Transparent Pricing'), findsOneWidget);
    expect(find.text('Annual billing'), findsOneWidget);
    expect(find.text('Monthly billing'), findsOneWidget);

    // Annual prices (default) from Stitch reference
    expect(find.text('\$99'), findsOneWidget);
    expect(find.text('\$299'), findsOneWidget);
    expect(find.text('\$799'), findsOneWidget);
    expect(find.text('Billed annually (\$1,188/yr)'), findsOneWidget);
    expect(find.text('Billed annually (\$3,588/yr)'), findsOneWidget);
    expect(find.text('Custom Enterprise scheduling available'), findsOneWidget);

    expect(find.text('Basic'), findsOneWidget);
    expect(find.text('Advanced'), findsOneWidget);
    expect(find.text('Expert / Hybrid'), findsOneWidget);
    expect(find.text('RECOMMENDED'), findsOneWidget);
  });

  testWidgets('Monthly toggle switches to Stitch monthly prices', (tester) async {
    await pumpPenloopWidget(tester, _buildPricing());
    await tester.pump();

    await tester.tap(find.text('Monthly billing'));
    await tester.pumpAndSettle();

    expect(find.text('\$120'), findsOneWidget);
    expect(find.text('\$350'), findsOneWidget);
    expect(find.text('\$899'), findsOneWidget);
    expect(find.text('\$99'), findsNothing);
    expect(find.text('Billed monthly (\$120/mo)'), findsOneWidget);
    expect(find.text('Billed monthly (\$350/mo)'), findsOneWidget);

    // Switch back to Annual
    await tester.tap(find.text('Annual billing'));
    await tester.pumpAndSettle();
    expect(find.text('\$99'), findsOneWidget);
    expect(find.text('\$299'), findsOneWidget);
    expect(find.text('\$799'), findsOneWidget);
  });

  testWidgets('Pricing shows rules of engagement, comparison and methodology',
      (tester) async {
    await pumpPenloopWidget(tester, _buildPricing());
    await tester.pump();

    await scrollUntilVisible(tester, find.text('Deterministic Rules of Engagement'));
    expect(find.text('Deterministic Rules of Engagement'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Comprehensive Feature Breakdown'));
    expect(find.text('Comprehensive Feature Breakdown'), findsOneWidget);
    expect(find.text('Target Ownership Verification'), findsOneWidget);
    expect(find.text('Unlimited Pool'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Engineered for Clean Engineering Retests'));
    expect(find.text('Engineered for Clean Engineering Retests'), findsOneWidget);
    expect(find.text('VERIFIED RE-TEST'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Engine v2.4 Operational'));
    expect(find.textContaining('© 2025 PenLoop Security Inc.'), findsOneWidget);
  });

  testWidgets('Selecting a plan shows confirmation and marks Current Plan',
      (tester) async {
    await pumpPenloopWidget(tester, _buildPricing());
    await tester.pump();

    final Finder selectBasic = find.text('Select Basic Plan');
    await scrollUntilVisible(tester, selectBasic);
    await tester.tap(selectBasic);
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    await tester.pumpAndSettle();

    expect(find.text('Current Plan'), findsOneWidget);
    expect(find.textContaining('Basic plan selected'), findsOneWidget);
  });
}
