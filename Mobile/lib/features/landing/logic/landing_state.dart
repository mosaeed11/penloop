// ==============================================================================
// Feature: landing | Layer: logic
// الملف: landing_state.dart
//
// حالات LandingCubit (Initial / Ready).
// ==============================================================================
import 'package:equatable/equatable.dart';

import '../data/models/regression_preview_model.dart';

enum LandingStatus { initial, ready }

class LandingState extends Equatable {
  const LandingState({required this.status, this.preview});

  const LandingState.initial() : this(status: LandingStatus.initial);

  const LandingState.ready(RegressionMonitorPreview preview)
      : this(status: LandingStatus.ready, preview: preview);

  final LandingStatus status;

  /// بيانات معاينة Regression Monitor (متاحة في حالة Ready).
  final RegressionMonitorPreview? preview;

  @override
  List<Object?> get props => [status, preview];
}
