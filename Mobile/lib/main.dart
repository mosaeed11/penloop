// ==============================================================================
// نقطة البداية للتطبيق (Entry Point)
// 1. WidgetsFlutterBinding.ensureInitialized()
// 2. تهيئة الـ Dependency Injection عبر setupDependencies()
// 3. تشغيل التطبيق عبر runApp(const PenloopApp())
// تنبيه للفريق: لا تضع أي Logic أو UI هنا.
// ==============================================================================
import 'package:flutter/material.dart';

import 'app.dart';
import 'core/di/injection_container.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await setupDependencies();
  runApp(const PenloopApp());
}
