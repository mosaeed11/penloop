// ==============================================================================
// Feature: auth | Layer: presentation
// الملف: pages/auth_page.dart
//
// ماذا يُكتب في هذا الملف؟
// شاشة 02 Sign Up & Log In: التبديل بين إنشاء حساب وتسجيل الدخول مع التحقق من المدخلات.
//
// قاعدة العمل الجماعي:
// - لا تضع هنا كوداً يخص فيتشر أخرى مباشرة؛ استخدم Core أو الـ Repository المخصص.
// ==============================================================================
import 'package:flutter/material.dart';
import '../../../../core/theme/app_colors.dart';
import '../widgets/auth_chrome.dart';
import '../widgets/auth_form.dart';

export '../widgets/auth_chrome.dart' show AuthMode;

class AuthPage extends StatefulWidget {
  final AuthMode initialMode;

  const AuthPage({
    super.key,
    this.initialMode = AuthMode.signUp,
  });

  @override
  State<AuthPage> createState() => _AuthPageState();
}

class _AuthPageState extends State<AuthPage> {
  late AuthMode _mode;

  @override
  void initState() {
    super.initState();
    _mode = widget.initialMode;
  }

  void _showFeedback(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          content: Text(message),
          behavior: SnackBarBehavior.floating,
        ),
      );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: AppColors.background,
      body: SafeArea(
        child: SingleChildScrollView(
          child: Column(
            children: [
              Center(
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 440),
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 20, 16, 36),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        AuthHeroHeader(
                          mode: _mode,
                          onDocsTap: () => _showFeedback(
                            'Auth Tier 1 Documentation preview.',
                          ),
                        ),
                        const SizedBox(height: 24),
                        AuthModeToggle(
                          mode: _mode,
                          onChanged: (next) => setState(() => _mode = next),
                        ),
                        const SizedBox(height: 24),
                        AuthForm(
                          mode: _mode,
                          onModeChanged: (next) => setState(() => _mode = next),
                          onFeedback: _showFeedback,
                        ),
                        const SizedBox(height: 24),
                        const AuthTrustBadges(),
                      ],
                    ),
                  ),
                ),
              ),
              AuthFooter(
                onLinkTap: (label) => _showFeedback('$label preview.'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
