import { Link } from 'react-router-dom';
import { navLinks } from '../config/site';
import './layout.css';

export default function TopNavbar() {
  return (
    <header className="bar">
      <Link to="/" className="logo">PenLoop<i /></Link>
      <nav className="bar-links">
        {navLinks.map(([label, to]) => <Link key={to} to={to}>{label}</Link>)}
      </nav>
      <div className="bar-actions">
        <Link to="/login">Sign In</Link>
        <Link to="/signup" className="bar-cta">Get Started</Link>
      </div>
    </header>
  );
}
