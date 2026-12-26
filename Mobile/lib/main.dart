// ==============================================================================
// نقطة البداية للتطبيق (Entry Point)
// يُكتب هنا:
// 1. WidgetsFlutterBinding.ensureInitialized()
// 2. تشغيل التطبيق عبر runApp(const PenloopApp())
// تنبيه للفريق: لا تضع أي Logic أو UI هنا.
// ==============================================================================
import 'package:flutter/material.dart';
import 'app.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const PenloopApp());
}
