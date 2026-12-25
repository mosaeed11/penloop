// ==============================================================================
// Feature: billing | Layer: data
// الملف: repositories/billing_repository.dart
//
// التواصل مع Endpoints: GET /billing/plans, POST /billing/subscribe.
// حالياً يوفر بيانات الباقات الثابتة المطابقة لـ Stitch reference
// (penloop_mobile_17_plans_pricing/code.html) إلى أن يُربط الـ API الحقيقي.
// ==============================================================================
import '../models/plan_model.dart';

class BillingRepository {
  const BillingRepository();

  /// جلب الباقات الثلاث (Basic / Advanced / Expert-Hybrid) بأسعارها.
  Future<List<PlanModel>> fetchPlans() async {
    return const [
      PlanModel(
        id: 'basic',
        tierLabel: 'Tier 01',
        name: 'Basic',
        shortLabel: 'Basic',
        tagline: 'For solo developers and simple static or brochure web applications.',
        scopeLabel: 'Standard Scope',
        annualPrice: 99,
        monthlyPrice: 120,
        annualNote: 'Billed annually (\$1,188/yr)',
        monthlyNote: 'Billed monthly (\$120/mo)',
        featuresTitle: 'Verification Parameters',
        features: [
          '1 verified website domain',
          'Monthly automated penetration tests',
          'OWASP Top 10 web discovery & safe checks',
          'Non-destructive safe testing (Max 2 req/sec)',
          'Technical finding reports & PDF export',
          'Re-test on demand (1 per cycle)',
        ],
        ctaLabel: 'Select Basic Plan',
      ),
      PlanModel(
        id: 'advanced',
        tierLabel: 'Tier 02',
        name: 'Advanced',
        shortLabel: 'Advanced',
        tagline: 'For growing web platforms, SaaS products, and active production APIs.',
        scopeLabel: 'Continuous Cycle',
        annualPrice: 299,
        monthlyPrice: 350,
        annualNote: 'Billed annually (\$3,588/yr)',
        monthlyNote: 'Billed monthly (\$350/mo)',
        featuresTitle: 'Full Continuous Scope',
        features: [
          'Up to 5 verified domains & subdomains',
          'Weekly automated tests & continuous re-testing',
          'Deep API logic & authenticated fuzzing (Max 8 req/sec)',
          'Full longitudinal regression tracking ("Came Back" alerts)',
          'Technical reports & Executive summary for leadership',
          'Unlimited single-click re-tests upon patch deployment',
        ],
        ctaLabel: 'Select Advanced Plan',
        isRecommended: true,
      ),
      PlanModel(
        id: 'expert',
        tierLabel: 'Tier 03',
        name: 'Expert / Hybrid',
        shortLabel: 'Expert',
        tagline:
            'For critical infrastructure requiring human penetration testing alongside automation.',
        scopeLabel: 'Hybrid Human + Engine',
        annualPrice: 799,
        monthlyPrice: 899,
        annualNote: 'Custom Enterprise scheduling available',
        monthlyNote: 'Custom Enterprise scheduling available',
        featuresTitle: 'Advanced + Human Verification',
        features: [
          'Everything in Advanced plan',
          'Dedicated human security analyst review on every cycle',
          'Manual attack path chaining & business logic validation',
          'Direct messaging with assigned certified security expert',
          'Priority re-test queues and expedited turnaround',
          'Custom Rules of Engagement & signed mutual agreements',
        ],
        ctaLabel: 'Select Expert Plan',
      ),
    ];
  }

  /// جدول المقارنة (Comprehensive Feature Breakdown).
  Future<List<FeatureComparisonRow>> fetchComparison() async {
    return const [
      FeatureComparisonRow(
        feature: 'Target Ownership Verification',
        subtitle: 'DNS TXT / Well-Known Token',
        basic: '1 Target',
        advanced: '5 Targets',
        expert: 'Unlimited Pool',
        expertHighlighted: true,
      ),
      FeatureComparisonRow(
        feature: 'Safety Ceiling (Req/sec)',
        subtitle: 'DoS-safe traffic pacing',
        basic: '2 req/s',
        advanced: '8 req/s',
        expert: 'Configurable',
        expertHighlighted: true,
      ),
      FeatureComparisonRow(
        feature: 'Single-Click Re-Tests',
        subtitle: 'Automated verification of deployed patches',
        basic: '1 / cycle',
        advanced: 'Unlimited',
        expert: 'Unlimited + Human',
        advancedHighlighted: true,
        expertHighlighted: true,
      ),
      FeatureComparisonRow(
        feature: 'Human Analyst Validation',
        subtitle: 'Manual triage eliminating 100% false positives',
        basic: '—',
        advanced: '—',
        expert: 'Included',
        basicMuted: true,
        advancedMuted: true,
        expertHighlighted: true,
      ),
      FeatureComparisonRow(
        feature: 'SOC2 / ISO 27001 Evidence Reports',
        subtitle: 'Cryptographically verifiable PDF audits',
        basic: '—',
        advanced: 'Included',
        expert: 'Signed Attestation',
        basicMuted: true,
        advancedHighlighted: true,
        expertHighlighted: true,
      ),
    ];
  }
}
