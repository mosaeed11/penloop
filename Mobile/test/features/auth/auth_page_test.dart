import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:penloop_mobile/core/theme/app_theme.dart';
import 'package:penloop_mobile/features/auth/presentation/pages/auth_page.dart';

void main() {
  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  Widget createSubject({AuthMode initialMode = AuthMode.signUp}) {
    return MaterialApp(
      theme: AppTheme.lightTheme,
      home: AuthPage(initialMode: initialMode),
    );
  }

  testWidgets('renders Sign Up mode by default and switches to Log In mode',
      (tester) async {
    await tester.pumpWidget(createSubject());

    expect(find.text('Create your PenLoop account'), findsOneWidget);
    expect(find.text('Full Name'), findsOneWidget);
    expect(find.text('Organization Name'), findsOneWidget);
    expect(find.text('Create Account & Continue'), findsOneWidget);

    await tester.tap(find.text('Log In').first);
    await tester.pumpAndSettle();

    expect(find.text('Sign in to PenLoop'), findsOneWidget);
    expect(find.text('Sign In to PenLoop'), findsOneWidget);
    expect(find.text('Hardware Token & SAML SSO'), findsOneWidget);
    expect(find.text('Full Name'), findsNothing);
  });

  testWidgets('validates empty Sign Up fields on submit', (tester) async {
    await tester.pumpWidget(createSubject());

    await tester.ensureVisible(find.text('Create Account & Continue'));
    await tester.tap(find.text('Create Account & Continue'));
    await tester.pumpAndSettle();

    expect(find.text('Full name is required'), findsOneWidget);
    expect(find.text('Work email is required'), findsOneWidget);
    expect(find.text('Organization name is required'), findsOneWidget);
    expect(find.text('Master security key is required'), findsOneWidget);
  });

  testWidgets('toggles password visibility in Log In mode', (tester) async {
    await tester.pumpWidget(createSubject());

    await tester.tap(find.text('Log In').first);
    await tester.pumpAndSettle();

    final visibilityIcon = find.byIcon(Icons.visibility_outlined);
    expect(visibilityIcon, findsOneWidget);
    await tester.ensureVisible(visibilityIcon);
    await tester.tap(visibilityIcon);
    await tester.pumpAndSettle();

    expect(find.byIcon(Icons.visibility_off_outlined), findsOneWidget);
  });
}
