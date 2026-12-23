import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuthForm } from '../../logic/useAuthForm';
import TopNavbar from '../../../../core/components/TopNavbar';
import Footer from '../../../../core/components/Footer';
import './AuthPage.css';

export default function AuthPage({ mode }) {
  // key بيصفّر الفورم لما تبدل بين التسجيل والدخول
  return <AuthScreen key={mode} isSignup={mode === 'signup'} />;
}

function AuthScreen({ isSignup }) {
  const { values, errors, status, strength, onChange, onSubmit } = useAuthForm(isSignup);
  const [show, setShow] = useState(false);

  const field = (name, label, hint, props) => (
    <label className="auth-field">
      <span className="auth-label">{label}<em>{hint}</em></span>
      <input name={name} value={values[name]} onChange={onChange} aria-invalid={!!errors[name]} {...props} />
      {errors[name] && <small>{errors[name]}</small>}
    </label>
  );

  return (
    <div className="auth">
      <TopNavbar />

      <main>
        <div className="auth-crumbs">
          <Link to="/">← Home</Link>
          <span className="auth-pill">AUTH TIER 1</span>
          <Link to="/docs">Documentation ↗</Link>
        </div>
        <span className="auth-pill auth-gate">● VERIFIED IDENTITY GATEWAY</span>
        <h1>{isSignup ? 'Create your PenLoop account' : 'Log in to PenLoop'}</h1>
        <p className="auth-sub">Authorized security assessment requires explicit verified credentials.</p>

        <form className="auth-card" onSubmit={onSubmit} noValidate>
          <nav className="auth-tabs">
            <Link to="/signup" className={isSignup ? 'on' : ''}>Sign Up</Link>
            <Link to="/login" className={isSignup ? '' : 'on'}>Log In</Link>
          </nav>

          {isSignup && field('fullName', 'Full Name', 'Legal / Audit', { placeholder: 'Sarah Jenkins', autoComplete: 'name' })}
          {field('email', 'Work Email', 'Organization domain', { type: 'email', placeholder: 'sarah@acme-corp.com', autoComplete: 'email' })}
          {isSignup && field('organizationName', 'Organization Name', 'Scope Entity', { placeholder: 'Acme Corp, Inc.', autoComplete: 'organization' })}
          {field('password', 'Master Security Key', isSignup ? 'min. 12 chars' : '', {
            type: show ? 'text' : 'password',
            placeholder: isSignup ? 'At least 12 characters' : '',
            autoComplete: isSignup ? 'new-password' : 'current-password',
          })}
          <button type="button" className="auth-show" onClick={() => setShow(!show)}>
            {show ? 'Hide key' : 'Show key'}
          </button>

          {isSignup && (
            <>
              <div className="auth-strength" aria-hidden="true">
                {[1, 2, 3, 4].map((n) => <span key={n} className={n <= strength ? 'on' : ''} />)}
              </div>
              <label className="auth-agree">
                <input type="checkbox" name="agree" checked={values.agree} onChange={onChange} />
                <span>I agree to the <Link to="/terms">Terms of Service</Link> and <Link to="/policy">PenLoop Usage &amp; Authorization Policy</Link>. I certify I have legal authority to request testing for registered domains.</span>
              </label>
              {errors.agree && <small className="auth-error">{errors.agree}</small>}
            </>
          )}

          <button className="auth-submit" disabled={status.loading}>
            {status.loading ? 'Please wait…' : isSignup ? 'Create Account & Continue' : 'Log In'}
          </button>
          <p role="status">{status.message}</p>
          <p className="auth-switch">
            {isSignup ? 'Already have an account?' : 'New to PenLoop?'}{' '}
            <Link to={isSignup ? '/login' : '/signup'}>{isSignup ? 'Log In' : 'Sign Up'}</Link>
          </p>
        </form>
        <div className="auth-note">
          <b>Strict zero-unauthorized scanning guarantee.</b> All requests are cryptographically audited and signed.
        </div>
      </main>
      <Footer />
    </div>
  );
}
