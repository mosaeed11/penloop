import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:penloop_mobile/core/theme/app_theme.dart';

/// يلف الـ widget بـ MaterialApp + AppTheme + إعدادات شاشة موبايل 390x844،
/// مع تعطيل الحركات حتى تعمل pumpAndSettle مع الأنيميشن النابض.
Future<void> pumpPenloopWidget(
  WidgetTester tester,
  Widget child, {
  Size size = const Size(390, 844),
}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1.0;
  addTearDown(tester.view.resetPhysicalSize);
  addTearDown(tester.view.resetDevicePixelRatio);

  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.lightTheme,
      debugShowCheckedModeBanner: false,
      home: Builder(
        builder: (context) => MediaQuery(
          data: MediaQuery.of(context).copyWith(disableAnimations: true),
          child: child,
        ),
      ),
    ),
  );
  await tester.pump();
}

/// يمرّر الـ SingleChildScrollView لأسفل حتى يظهر نص معين.
Future<void> scrollUntilVisible(WidgetTester tester, Finder finder) async {
  await tester.scrollUntilVisible(
    finder,
    300,
    scrollable: find.byType(Scrollable).first,
  );
  await tester.pump();
}
