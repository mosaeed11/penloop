import { Link } from 'react-router-dom';
import { footerLinks } from '../config/site';
import './layout.css';

export default function Footer() {
  return (
    <footer className="foot">
      <div className="foot-row">
        <Link to="/" className="logo">PenLoop<i /></Link>
        <nav>{footerLinks.map(([label, to]) => <Link key={label} to={to}>{label}</Link>)}</nav>
      </div>
      <p>© {new Date().getFullYear()} PenLoop. Continuous verification without noise.</p>
    </footer>
  );
}
