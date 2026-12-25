// ==============================================================================
// الـ Root Widget للتطبيق (PenloopApp)
// - ربط MaterialApp.router مع AppRouter
// - تطبيق AppTheme (Calm Security Architecture)
// - توفير الـ Global Cubits (مثل AuthCubit) عبر MultiBlocProvider عند تنفيذها
// ==============================================================================
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import 'core/routing/app_router.dart';
import 'core/theme/app_theme.dart';

class PenloopApp extends StatefulWidget {
  const PenloopApp({super.key});

  @override
  State<PenloopApp> createState() => _PenloopAppState();
}

class _PenloopAppState extends State<PenloopApp> {
  late final GoRouter _router = AppRouter.create();

  @override
  void dispose() {
    _router.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return MaterialApp.router(
      title: 'PenLoop',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      routerConfig: _router,
    );
  }
}
