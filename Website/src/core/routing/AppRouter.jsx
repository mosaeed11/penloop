import { Routes, Route, Navigate } from 'react-router-dom';
import AuthPage from '../../features/auth/presentation/pages/AuthPage';

export default function AppRouter() {
  return (
    <Routes>
      <Route path="/signup" element={<AuthPage mode="signup" />} />
      <Route path="/login" element={<AuthPage mode="login" />} />
      <Route path="*" element={<Navigate to="/signup" replace />} />
    </Routes>
  );
}
