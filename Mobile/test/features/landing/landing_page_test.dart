import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:penloop_mobile/features/landing/data/repositories/landing_repository.dart';
import 'package:penloop_mobile/features/landing/logic/landing_cubit.dart';
import 'package:penloop_mobile/features/landing/presentation/pages/landing_page.dart';

import '../../helpers/pump_helpers.dart';

Widget _buildLanding({VoidCallback? onOpenPricing}) {
  return BlocProvider<LandingCubit>(
    create: (_) => LandingCubit(const LandingRepository())..load(),
    child: LandingPage(onOpenPricing: onOpenPricing),
  );
}

void main() {
  testWidgets('Landing renders hero, regression monitor, how-it-works, reports, CTA',
      (tester) async {
    await pumpPenloopWidget(tester, _buildLanding());
    await tester.pump();

    // Hero
    expect(
      find.text('Continuous web penetration testing that remembers your past '
          'vulnerabilities.'),
      findsOneWidget,
    );
    expect(find.text('Get Started'), findsWidgets);
    expect(find.text('See how verification works'), findsOneWidget);

    // Regression Monitor (data from repository)
    expect(find.text('api.production-scope.net'), findsOneWidget);
    expect(find.text('Weekly Target'), findsOneWidget);
    expect(find.text('Stateful Session Injection'), findsOneWidget);
    expect(find.text('Regression Detected'), findsOneWidget);
    expect(find.text('Request re-test'), findsWidgets);

    // Sections further down
    await scrollUntilVisible(tester, find.text('How PenLoop Works'));
    expect(find.text('How PenLoop Works'), findsOneWidget);
    expect(find.text('Verify your domain'), findsOneWidget);
    expect(find.text('Authorize the scope'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Actionable for engineers. Clear for leadership.'));
    expect(find.text('Detailed Technical Report'), findsOneWidget);
    expect(find.text('Executive Summary'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Ready to safeguard your website over time?'));
    expect(find.text('Verify My Domain'), findsOneWidget);
    expect(find.text('Start Free Assessment'), findsOneWidget);
    expect(find.text('No credit card required'), findsOneWidget);

    await scrollUntilVisible(tester, find.text('Engine v2.4 Operational'));
    expect(find.textContaining('© 2025 PenLoop Security Inc.'), findsOneWidget);
  });

  testWidgets('Landing menu toggle opens collapsed nav and Pricing triggers callback',
      (tester) async {
    int pricingTaps = 0;
    await pumpPenloopWidget(
      tester,
      _buildLanding(onOpenPricing: () => pricingTaps++),
    );
    await tester.pump();

    expect(find.text('Sign In'), findsNothing);
    await tester.tap(find.byIcon(Icons.menu));
    await tester.pumpAndSettle();

    expect(find.text('Sign In'), findsOneWidget);
    expect(find.text('Pricing'), findsOneWidget);

    await tester.tap(find.text('Pricing'));
    await tester.pumpAndSettle();

    expect(pricingTaps, 1);
    expect(find.text('Sign In'), findsNothing);
  });

  testWidgets('Landing copy token button toggles to check icon', (tester) async {
    await pumpPenloopWidget(tester, _buildLanding());
    await tester.pump();

    await scrollUntilVisible(tester, find.text('penloop-verification=pl_live_9f81bc28d701'));
    expect(find.byIcon(Icons.content_copy), findsOneWidget);

    await tester.tap(find.byIcon(Icons.content_copy));
    await tester.pump();

    expect(find.byIcon(Icons.check), findsWidgets);
  });
}
