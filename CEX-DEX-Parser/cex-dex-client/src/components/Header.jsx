import './Header.css';
import { FaTelegramPlane, FaGithub } from 'react-icons/fa';

function formatTime(date) {
  if (!date) return '—';
  return date.toLocaleTimeString('en-US', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
}

export default function Header({ connected, lastUpdated, refreshing, onRefresh, onHome }) {
  const brand = (
    <>
      <span className="header-logo">
        <span className="logo-crypto">Crypto</span>
        <span className="logo-scan">Scan</span>
      </span>
      <span className="header-tagline">Arbitrage Dashboard</span>
    </>
  );

  return (
    <header className="header">
      {onHome ? (
        <button type="button" className="header-brand header-brand--link" onClick={onHome} aria-label="Home" title="Back to home">
          {brand}
        </button>
      ) : (
        <div className="header-brand">{brand}</div>
      )}

      <div className="header-meta">
        <div className="header-updated">
          <span className="meta-label">Updated</span>
          <span className="meta-value">{formatTime(lastUpdated)}</span>
        </div>

        <button
          className={`refresh-btn ${refreshing ? 'spinning' : ''}`}
          onClick={onRefresh}
          disabled={refreshing}
          title="Refresh prices"
        >
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
            <polyline points="23 4 23 10 17 10" />
            <polyline points="1 20 1 14 7 14" />
            <path d="M3.51 9a9 9 0 0114.13-3.36L23 10M1 14l5.36 4.36A9 9 0 0020.49 15" />
          </svg>
        </button>
        <a
          className="refresh-btn telegram-btn"
          href="https://t.me/CryptoScanAlertsBot?start=1"
          target="_blank"
          rel="noopener noreferrer"
          title="Get alerts on Telegram"
          aria-label="Get alerts on Telegram"
        >
          <FaTelegramPlane />
        </a>
        <a
          className="refresh-btn github-btn"
          href="https://github.com/nowell01/CryptoScan"
          target="_blank"
          rel="noopener noreferrer"
          title="View source on GitHub"
          aria-label="View source on GitHub"
        >
          <FaGithub />
        </a>
      </div>
    </header>
  );
}
