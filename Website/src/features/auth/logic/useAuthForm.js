import { useState } from 'react';
import * as authApi from '../data/authApi';

const empty = { fullName: '', email: '', organizationName: '', password: '', agree: false };

export function useAuthForm(isSignup) {
  const [values, setValues] = useState(empty);
  const [errors, setErrors] = useState({});
  const [status, setStatus] = useState({ loading: false, message: '' });

  const onChange = (e) => {
    const { name, value, type, checked } = e.target;
    setValues((v) => ({ ...v, [name]: type === 'checkbox' ? checked : value }));
    setErrors((x) => ({ ...x, [name]: '' }));
  };

  const validate = () => {
    const x = {};
    if (!/^\S+@\S+\.\S+$/.test(values.email)) x.email = 'Enter a valid email address.';
    if (!values.password) x.password = 'Enter your password.';
    if (isSignup) {
      if (!values.fullName.trim()) x.fullName = 'Enter your full name.';
      if (!values.organizationName.trim()) x.organizationName = 'Enter your organization name.';
      if (values.password.length < 12) x.password = 'Use at least 12 characters.';
      if (!values.agree) x.agree = 'Accept the terms to continue.';
    }
    setErrors(x);
    return Object.keys(x).length === 0;
  };

  const onSubmit = async (e) => {
    e.preventDefault();
    if (!validate()) return;
    setStatus({ loading: true, message: '' });
    const { fullName, email, organizationName, password } = values;
    try {
      if (isSignup) await authApi.register({ fullName, email, organizationName, password });
      else await authApi.login({ email, password });
      setStatus({ loading: false, message: isSignup ? 'Account created.' : 'Logged in.' });
    } catch (err) {
      setStatus({
        loading: false,
        message: err.response?.data?.message || 'Could not reach the server. Try again.',
      });
    }
  };

  const strength = [/.{8,}/, /.{12,}/, /[A-Z]/, /[\d\W]/].filter((r) => r.test(values.password)).length;

  return { values, errors, status, strength, onChange, onSubmit };
}
