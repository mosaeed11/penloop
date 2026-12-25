// ==============================================================================
// Feature: landing | Layer: logic
// الملف: landing_cubit.dart
//
// Cubit صفحة الهبوط: يدير حالة العرض المبدئي (Initial → Ready) ويجلب بيانات
// معاينة Regression Monitor من الـ LandingRepository.
// التنقل لشاشة التسجيل أو الباقات يتم من طبقة الـ UI عبر الـ Router.
// ==============================================================================
import 'package:flutter_bloc/flutter_bloc.dart';

import '../data/repositories/landing_repository.dart';
import 'landing_state.dart';

class LandingCubit extends Cubit<LandingState> {
  LandingCubit(this._repository) : super(const LandingState.initial());

  final LandingRepository _repository;

  /// تحميل بيانات معاينة Regression Monitor.
  Future<void> load() async {
    if (state.status == LandingStatus.ready) return;
    final preview = await _repository.fetchRegressionPreview();
    if (isClosed) return;
    emit(LandingState.ready(preview));
  }
}
