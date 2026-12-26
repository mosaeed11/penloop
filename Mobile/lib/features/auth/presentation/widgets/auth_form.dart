// ==============================================================================
// Feature: auth | Layer: presentation
// الملف: widgets/auth_form.dart
//
// ماذا يُكتب في هذا الملف؟
// نموذج إدخال بيانات التسجيل والدخول مع إظهار/إخفاء كلمة المرور، ومؤشر قوة
// كلمة المرور، والتحقق من المدخلات.
//
// قاعدة العمل الجماعي:
// - لا تضع هنا كوداً يخص فيتشر أخرى مباشرة؛ استخدم Core أو الـ Repository المخصص.
// ==============================================================================
import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import '../../../../core/theme/app_colors.dart';
import '../../../../core/theme/app_theme.dart';
import 'auth_chrome.dart';

class AuthForm extends StatefulWidget {
  final AuthMode mode;
  final ValueChanged<AuthMode> onModeChanged;
  final void Function(String message) onFeedback;

  const AuthForm({
    super.key,
    required this.mode,
    required this.onModeChanged,
    required this.onFeedback,
  });

  @override
  State<AuthForm> createState() => _AuthFormState();
}

class _AuthFormState extends State<AuthForm> {
  final _signUpFormKey = GlobalKey<FormState>();
  final _logInFormKey = GlobalKey<FormState>();

  // Sign Up controllers
  final _fullNameController = TextEditingController();
  final _signUpEmailController = TextEditingController();
  final _orgNameController = TextEditingController();
  final _signUpPasswordController = TextEditingController();

  // Log In controllers
  final _logInEmailController = TextEditingController();
  final _logInPasswordController = TextEditingController();

  bool _obscureSignUpPassword = true;
  bool _obscureLogInPassword = true;
  bool _agreedToPolicy = false;
  bool _rememberDevice = false;
  int _passwordStrength = 0;

  @override
  void initState() {
    super.initState();
    _signUpPasswordController.addListener(_updatePasswordStrength);
  }

  @override
  void dispose() {
    _signUpPasswordController.removeListener(_updatePasswordStrength);
    _fullNameController.dispose();
    _signUpEmailController.dispose();
    _orgNameController.dispose();
    _signUpPasswordController.dispose();
    _logInEmailController.dispose();
    _logInPasswordController.dispose();
    super.dispose();
  }

  void _updatePasswordStrength() {
    final value = _signUpPasswordController.text;
    int score = 0;
    if (value.isNotEmpty) score++;
    if (value.length >= 8) score++;
    if (value.length >= 12) score++;
    final hasMixed = value.contains(RegExp(r'[A-Z]')) &&
        value.contains(RegExp(r'[0-9!@#\$%^&*(),.?":{}|<>]'));
    if (value.length >= 12 && hasMixed) score++;

    if (score != _passwordStrength) {
      setState(() => _passwordStrength = score);
    }
  }

  String? _validateEmail(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) return 'Work email is required';
    final emailRegex = RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$');
    if (!emailRegex.hasMatch(text)) return 'Enter a valid work email';
    return null;
  }

  void _handleSignUpSubmit() {
    final isValid = _signUpFormKey.currentState?.validate() ?? false;
    if (!isValid) return;

    if (!_agreedToPolicy) {
      widget.onFeedback(
        'Please accept the Terms of Service & Authorization Policy to continue.',
      );
      return;
    }

    widget.onFeedback(
      'Sign Up validated for ${_signUpEmailController.text.trim()} (UI preview).',
    );
  }

  void _handleLogInSubmit() {
    final isValid = _logInFormKey.currentState?.validate() ?? false;
    if (!isValid) return;

    widget.onFeedback(
      'Sign In validated for ${_logInEmailController.text.trim()} (UI preview).',
    );
  }

  @override
  Widget build(BuildContext context) {
    return widget.mode == AuthMode.signUp
        ? _buildSignUpPanel()
        : _buildLogInPanel();
  }

  Widget _buildSignUpPanel() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        _FormCard(
          child: Form(
            key: _signUpFormKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                _LabeledTextField(
                  label: 'Full Name',
                  rightTag: 'LEGAL / AUDIT',
                  hintText: 'Sarah Jenkins',
                  controller: _fullNameController,
                  keyboardType: TextInputType.name,
                  textInputAction: TextInputAction.next,
                  validator: (v) => (v == null || v.trim().isEmpty)
                      ? 'Full name is required'
                      : null,
                ),
                const SizedBox(height: 16),
                _LabeledTextField(
                  label: 'Work Email',
                  rightTag: 'ORGANIZATION DOMAIN',
                  hintText: 'sarah@acme-corp.com',
                  controller: _signUpEmailController,
                  keyboardType: TextInputType.emailAddress,
                  textInputAction: TextInputAction.next,
                  validator: _validateEmail,
                ),
                const SizedBox(height: 16),
                _LabeledTextField(
                  label: 'Organization Name',
                  rightTag: 'SCOPE ENTITY',
                  hintText: 'Acme Corp, Inc.',
                  controller: _orgNameController,
                  textInputAction: TextInputAction.next,
                  validator: (v) => (v == null || v.trim().isEmpty)
                      ? 'Organization name is required'
                      : null,
                ),
                const SizedBox(height: 16),
                _LabeledTextField(
                  label: 'Master Security Key',
                  rightTag: 'MIN. 12 CHARS',
                  rightIcon: Icons.lock_outline,
                  hintText: '••••••••••••••••',
                  controller: _signUpPasswordController,
                  obscureText: _obscureSignUpPassword,
                  textInputAction: TextInputAction.done,
                  onToggleObscure: () => setState(
                    () => _obscureSignUpPassword = !_obscureSignUpPassword,
                  ),
                  validator: (v) {
                    if (v == null || v.isEmpty) {
                      return 'Master security key is required';
                    }
                    if (v.length < 12) {
                      return 'Must be at least 12 characters';
                    }
                    return null;
                  },
                ),
                const SizedBox(height: 10),
                _PasswordStrengthBar(strength: _passwordStrength),
              ],
            ),
          ),
        ),
        const SizedBox(height: 20),
        InkWell(
          onTap: () => setState(() => _agreedToPolicy = !_agreedToPolicy),
          borderRadius: BorderRadius.circular(8),
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 4),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                SizedBox(
                  width: 24,
                  height: 24,
                  child: Checkbox(
                    value: _agreedToPolicy,
                    onChanged: (val) =>
                        setState(() => _agreedToPolicy = val ?? false),
                    activeColor: AppColors.primaryTeal,
                    side: const BorderSide(color: AppColors.borderHover),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(4),
                    ),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: RichText(
                    text: TextSpan(
                      style: AppTypography.bodySm.copyWith(
                        color: AppColors.textOnSurfaceVariant,
                        height: 1.5,
                      ),
                      children: [
                        const TextSpan(text: 'I agree to the '),
                        TextSpan(
                          text: 'Terms of Service',
                          style: AppTypography.bodySm.copyWith(
                            color: AppColors.primaryTeal,
                            fontWeight: FontWeight.w500,
                            decoration: TextDecoration.underline,
                          ),
                          recognizer: TapGestureRecognizer()
                            ..onTap = () => widget.onFeedback(
                                  'Terms of Service preview.',
                                ),
                        ),
                        const TextSpan(text: ' and '),
                        TextSpan(
                          text: 'PenLoop Usage & Authorization Policy',
                          style: AppTypography.bodySm.copyWith(
                            color: AppColors.primaryTeal,
                            fontWeight: FontWeight.w500,
                            decoration: TextDecoration.underline,
                          ),
                          recognizer: TapGestureRecognizer()
                            ..onTap = () => widget.onFeedback(
                                  'Usage & Authorization Policy preview.',
                                ),
                        ),
                        const TextSpan(
                          text:
                              '. I certify I have legal authority to request testing for registered domains.',
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: 20),
        _PrimaryAuthButton(
          label: 'Create Account & Continue',
          icon: Icons.arrow_forward,
          onPressed: _handleSignUpSubmit,
        ),
        const SizedBox(height: 16),
        _ModeSwitchPrompt(
          prompt: 'Already have an account?',
          actionLabel: 'Log In',
          onTap: () => widget.onModeChanged(AuthMode.logIn),
        ),
      ],
    );
  }

  Widget _buildLogInPanel() {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        _FormCard(
          child: Form(
            key: _logInFormKey,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                _LabeledTextField(
                  label: 'Work Email',
                  rightTag: 'SSO READY',
                  hintText: 'sarah@acme-corp.com',
                  controller: _logInEmailController,
                  keyboardType: TextInputType.emailAddress,
                  textInputAction: TextInputAction.next,
                  validator: _validateEmail,
                ),
                const SizedBox(height: 16),
                _LabeledTextField(
                  label: 'Password',
                  rightActionLabel: 'Forgot password?',
                  onRightActionTap: () => widget.onFeedback(
                    'Password reset flow will be connected to backend.',
                  ),
                  hintText: '••••••••••••••••',
                  controller: _logInPasswordController,
                  obscureText: _obscureLogInPassword,
                  textInputAction: TextInputAction.done,
                  onToggleObscure: () => setState(
                    () => _obscureLogInPassword = !_obscureLogInPassword,
                  ),
                  validator: (v) => (v == null || v.isEmpty)
                      ? 'Password is required'
                      : null,
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: 16),
        InkWell(
          onTap: () => setState(() => _rememberDevice = !_rememberDevice),
          borderRadius: BorderRadius.circular(8),
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: 44),
            child: Row(
              children: [
                SizedBox(
                  width: 24,
                  height: 24,
                  child: Checkbox(
                    value: _rememberDevice,
                    onChanged: (val) =>
                        setState(() => _rememberDevice = val ?? false),
                    activeColor: AppColors.primaryTeal,
                    side: const BorderSide(color: AppColors.borderHover),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(4),
                    ),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    'Remember 30 days on this device',
                    style: AppTypography.bodySm.copyWith(
                      color: AppColors.textOnSurfaceVariant,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: 16),
        _PrimaryAuthButton(
          label: 'Sign In to PenLoop',
          icon: Icons.login,
          onPressed: _handleLogInSubmit,
        ),
        const SizedBox(height: 20),
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(
            color: AppColors.surfaceLow,
            borderRadius: BorderRadius.circular(12),
            border: Border.all(color: AppColors.border),
          ),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Padding(
                padding: EdgeInsets.only(top: 2),
                child: Icon(
                  Icons.verified_user_outlined,
                  size: 18,
                  color: AppColors.primaryTeal,
                ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Hardware Token & SAML SSO',
                      style: AppTypography.bodySm.copyWith(
                        color: AppColors.textPrimary,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Text(
                      'Enterprise domains with Okta or Azure AD enforce mandatory single sign-on redirect.',
                      style: AppTypography.bodySm.copyWith(
                        color: AppColors.textOnSurfaceVariant,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        _ModeSwitchPrompt(
          prompt: 'Need a verified workspace?',
          actionLabel: 'Sign Up',
          onTap: () => widget.onModeChanged(AuthMode.signUp),
        ),
      ],
    );
  }
}

class _FormCard extends StatelessWidget {
  final Widget child;

  const _FormCard({required this.child});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: AppColors.border),
        boxShadow: const [
          BoxShadow(
            color: Color(0x080F172A),
            blurRadius: 6,
            offset: Offset(0, 2),
          ),
        ],
      ),
      child: child,
    );
  }
}

class _LabeledTextField extends StatelessWidget {
  final String label;
  final String? rightTag;
  final IconData? rightIcon;
  final String? rightActionLabel;
  final VoidCallback? onRightActionTap;
  final String hintText;
  final TextEditingController controller;
  final TextInputType? keyboardType;
  final TextInputAction? textInputAction;
  final bool obscureText;
  final VoidCallback? onToggleObscure;
  final String? Function(String?)? validator;

  const _LabeledTextField({
    required this.label,
    this.rightTag,
    this.rightIcon,
    this.rightActionLabel,
    this.onRightActionTap,
    required this.hintText,
    required this.controller,
    this.keyboardType,
    this.textInputAction,
    this.obscureText = false,
    this.onToggleObscure,
    this.validator,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SizedBox(
          width: double.infinity,
          child: Wrap(
            alignment: WrapAlignment.spaceBetween,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: 8,
            runSpacing: 4,
            children: [
              Text(
                label,
                style: AppTypography.bodySm.copyWith(
                  color: AppColors.textPrimary,
                  fontWeight: FontWeight.w500,
                ),
              ),
              if (rightActionLabel != null)
                InkWell(
                  onTap: onRightActionTap,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(vertical: 2),
                    child: Text(
                      rightActionLabel!,
                      style: AppTypography.bodySm.copyWith(
                        color: AppColors.primaryTeal,
                        fontWeight: FontWeight.w500,
                      ),
                    ),
                  ),
                )
              else if (rightTag != null)
                Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    if (rightIcon != null) ...[
                      Icon(rightIcon, size: 13, color: AppColors.outline),
                      const SizedBox(width: 4),
                    ],
                    Text(
                      rightTag!,
                      style: AppTypography.codeSm.copyWith(
                        color: AppColors.outline,
                        letterSpacing: 0.5,
                      ),
                    ),
                  ],
                ),
            ],
          ),
        ),
        const SizedBox(height: 6),
        TextFormField(
          controller: controller,
          keyboardType: keyboardType,
          textInputAction: textInputAction,
          obscureText: obscureText,
          validator: validator,
          style: AppTypography.bodyMd,
          decoration: InputDecoration(
            hintText: hintText,
            suffixIcon: onToggleObscure != null
                ? IconButton(
                    onPressed: onToggleObscure,
                    tooltip: 'Toggle password visibility',
                    icon: Icon(
                      obscureText
                          ? Icons.visibility_outlined
                          : Icons.visibility_off_outlined,
                      size: 20,
                      color: AppColors.outline,
                    ),
                  )
                : null,
          ),
        ),
      ],
    );
  }
}

class _PasswordStrengthBar extends StatelessWidget {
  final int strength; // 0..4

  const _PasswordStrengthBar({required this.strength});

  @override
  Widget build(BuildContext context) {
    return Row(
      children: List.generate(4, (index) {
        Color color;
        if (index < strength) {
          color = index == 0 || strength >= 3
              ? AppColors.primaryTeal
              : AppColors.primaryTeal.withValues(alpha: 0.45);
        } else {
          color = AppColors.border;
        }
        return Expanded(
          child: Padding(
            padding: EdgeInsets.only(right: index < 3 ? 4 : 0),
            child: AnimatedContainer(
              duration: const Duration(milliseconds: 180),
              height: 4,
              decoration: BoxDecoration(
                color: color,
                borderRadius: BorderRadius.circular(999),
              ),
            ),
          ),
        );
      }),
    );
  }
}

class _PrimaryAuthButton extends StatelessWidget {
  final String label;
  final IconData icon;
  final VoidCallback onPressed;

  const _PrimaryAuthButton({
    required this.label,
    required this.icon,
    required this.onPressed,
  });

  @override
  Widget build(BuildContext context) {
    return SizedBox(
      width: double.infinity,
      child: ElevatedButton(
        onPressed: onPressed,
        style: ElevatedButton.styleFrom(
          minimumSize: const Size.fromHeight(48),
          backgroundColor: AppColors.primaryTeal,
          foregroundColor: AppColors.onPrimary,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
        ),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Flexible(
              child: Text(
                label,
                overflow: TextOverflow.ellipsis,
                style: AppTypography.bodyMd.copyWith(
                  color: AppColors.onPrimary,
                  fontWeight: FontWeight.w500,
                ),
              ),
            ),
            const SizedBox(width: 8),
            Icon(icon, size: 18),
          ],
        ),
      ),
    );
  }
}

class _ModeSwitchPrompt extends StatelessWidget {
  final String prompt;
  final String actionLabel;
  final VoidCallback onTap;

  const _ModeSwitchPrompt({
    required this.prompt,
    required this.actionLabel,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Wrap(
      alignment: WrapAlignment.center,
      crossAxisAlignment: WrapCrossAlignment.center,
      children: [
        Text(
          '$prompt ',
          style: AppTypography.bodySm.copyWith(
            color: AppColors.textOnSurfaceVariant,
          ),
        ),
        InkWell(
          onTap: onTap,
          borderRadius: BorderRadius.circular(6),
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 8),
            child: Text(
              actionLabel,
              style: AppTypography.bodySm.copyWith(
                color: AppColors.primaryTeal,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
        ),
      ],
    );
  }
}
