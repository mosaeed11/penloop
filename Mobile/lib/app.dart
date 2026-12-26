// ==============================================================================
// الـ Root Widget للتطبيق (PenloopApp)
// يُكتب هنا:
// - ربط MaterialApp مع AppTheme (Calm Security Architecture)
// ==============================================================================
import 'package:flutter/material.dart';
import 'core/theme/app_theme.dart';
import 'features/auth/presentation/pages/auth_page.dart';

class PenloopApp extends StatelessWidget {
  const PenloopApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'PenLoop',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      home: const AuthPage(),
    );
  }
}
