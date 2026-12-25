import { FaEnvelope, FaLinkedin, FaTelegramPlane } from 'react-icons/fa';
import { CONTACTS } from '../config/contacts';
import './Header.css';
import './Welcome.css';

const KPIS = [
  {
    label: 'Spread',
    title: 'Spread at real order size',
    text: 'We measure the cost of executing a realistic order, not just the top of the book, and compare it against your agreed maximum.',
    example: 'e.g. ≤ 150 bps at $1,000',
  },
  {
    label: 'Depth',
    title: 'Depth on both sides',
    text: 'Bid and ask liquidity within a set band around the mid price, checked every second, so thin books cannot hide between snapshots.',
    example: 'e.g. ≥ $5,000 per side within ±2%',
  },
  {
    label: 'Uptime',
    title: 'Time within target',
    text: 'The share of time your token actually met every commitment, reported per day, with the worst hours highlighted.',
    example: 'e.g. ≥ 90% of the time',
  },
];

const STEPS = [
  {
    title: 'Agree the targets',
    text: 'Share the KPIs from your market-making agreement: spread, depth band and uptime, per exchange and pair.',
  },
  {
    title: 'Continuous monitoring',
    text: 'We stream live order books from the exchanges and sample every pair once a second, around the clock.',
  },
  {
    title: 'Alerts and weekly reports',
    text: 'Sustained breaches trigger a private Telegram alert. Every week you receive a report with coverage, uptime and an executive summary.',
  },
];

const BENEFITS = [
  {
    title: 'Independent evidence',
    text: 'Third-party data on your market maker’s performance, ready for performance reviews and contract renewals.',
  },
  {
    title: 'Early warning',
    text: 'Know about deteriorating liquidity within minutes, not when your community or an exchange points it out.',
  },
  {
    title: 'Board-ready reporting',
    text: 'Clear weekly reports your team, investors and partners can read without digging through raw market data.',
  },
];

const CONTACT_LINKS = [
  CONTACTS.email && { key: 'email', label: 'Email', value: CONTACTS.email, href: `mailto:${CONTACTS.email}`, Icon: FaEnvelope, external: false },
  CONTACTS.linkedin && { key: 'linkedin', label: 'LinkedIn', value: 'Connect on LinkedIn', href: CONTACTS.linkedin, Icon: FaLinkedin, external: true },
  CONTACTS.telegram && { key: 'telegram', label: 'Telegram', value: 'Message on Telegram', href: CONTACTS.telegram, Icon: FaTelegramPlane, external: true },
].filter(Boolean);

export default function Welcome({ onEnter }) {
  return (
    <main className="welcome">
      <section className="welcome-hero">
        <span className="header-logo welcome-logo">
          <span className="logo-crypto">Crypto</span>
          <span className="logo-scan">Scan</span>
        </span>
        <span className="welcome-eyebrow">Liquidity Watchdog</span>
        <h1 className="welcome-title">Know whether your market maker is delivering</h1>
        <p className="welcome-lead">
          Independent, around-the-clock monitoring of your token’s liquidity on centralized exchanges.
          We verify spread, depth and uptime against your agreed targets and tell you the moment they slip.
        </p>
        <div className="welcome-actions">
          {CONTACT_LINKS.length > 0 && (
            <a className="welcome-cta" href="#contacts">Request a pilot</a>
          )}
          <button type="button" className="welcome-secondary" onClick={onEnter}>
            View live market dashboard
          </button>
        </div>
      </section>

      <section className="welcome-section" aria-labelledby="kpis-title">
        <h2 className="welcome-section-title" id="kpis-title">What we monitor</h2>
        <p className="welcome-section-lead">
          The three commitments that define healthy liquidity, measured continuously against your own targets.
        </p>
        <div className="welcome-grid">
          {KPIS.map(k => (
            <article className="welcome-card" key={k.label}>
              <span className="welcome-card__tag">{k.label}</span>
              <h3 className="welcome-card__title">{k.title}</h3>
              <p className="welcome-card__text">{k.text}</p>
              <span className="welcome-card__example">{k.example}</span>
            </article>
          ))}
        </div>
      </section>

      <section className="welcome-section" aria-labelledby="how-title">
        <h2 className="welcome-section-title" id="how-title">How it works</h2>
        <ol className="welcome-steps">
          {STEPS.map((s, i) => (
            <li className="welcome-step" key={s.title}>
              <span className="welcome-step__num">{String(i + 1).padStart(2, '0')}</span>
              <h3 className="welcome-card__title">{s.title}</h3>
              <p className="welcome-card__text">{s.text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section className="welcome-section" aria-labelledby="why-title">
        <h2 className="welcome-section-title" id="why-title">Why token teams use it</h2>
        <div className="welcome-grid">
          {BENEFITS.map(b => (
            <article className="welcome-card welcome-card--plain" key={b.title}>
              <h3 className="welcome-card__title">{b.title}</h3>
              <p className="welcome-card__text">{b.text}</p>
            </article>
          ))}
        </div>
      </section>

      {CONTACT_LINKS.length > 0 && (
        <section className="welcome-contacts" id="contacts">
          <h2 className="welcome-section-title">Start a pilot</h2>
          <p className="welcome-contacts__text">
            Tell us which token, exchanges and targets matter to you, and we will set up monitoring and walk you through your first report.
          </p>
          <ul className="welcome-contacts__list">
            {CONTACT_LINKS.map(({ key, label, value, href, Icon, external }) => (
              <li key={key}>
                <a
                  className="welcome-contact"
                  href={href}
                  {...(external ? { target: '_blank', rel: 'noopener noreferrer' } : {})}
                >
                  <Icon className="welcome-contact__icon" aria-hidden="true" />
                  <span className="welcome-contact__label">{label}</span>
                  <span className="welcome-contact__value">{value}</span>
                </a>
              </li>
            ))}
          </ul>
        </section>
      )}

      <footer className="welcome-footer">
        <span>© {new Date().getFullYear()} CryptoScan · Liquidity Watchdog</span>
      </footer>
    </main>
  );
}
