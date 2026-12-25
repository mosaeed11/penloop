// ==============================================================================
// ظلال نظام التصميم (Calm Security Architecture - من DESIGN.md / tokens.css)
// ظلال خفيفة جداً (ambient) للكروت والهيدر والكروت المميزة.
// ==============================================================================
import 'package:flutter/material.dart';

class AppShadows {
  AppShadows._();

  /// Tailwind `shadow-sm`: ظل خفيف للكروت والهيدر والشارات.
  static const List<BoxShadow> sm = [
    BoxShadow(
      color: Color(0x0D000000),
      blurRadius: 2,
      offset: Offset(0, 1),
    ),
  ];

  /// Tailwind `shadow-md`: ظل أعلى قليلاً للكارت المميز (Recommended).
  static const List<BoxShadow> md = [
    BoxShadow(
      color: Color(0x1A000000),
      blurRadius: 6,
      offset: Offset(0, 4),
    ),
    BoxShadow(
      color: Color(0x1A000000),
      blurRadius: 4,
      offset: Offset(0, 2),
    ),
  ];
}
