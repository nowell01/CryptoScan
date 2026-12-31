import { useRef } from 'react';
import { LazyMotion, MotionConfig, useMotionValue, useScroll } from 'motion/react';
import { FaEnvelope, FaLinkedin, FaTelegramPlane } from 'react-icons/fa';
import { CONTACTS } from '../config/contacts';
import { MotionPrefsProvider, useMediaQuery, useMotionPrefs } from './welcome/MotionPrefs';
import GuardScene, { GuardCopy } from './welcome/GuardScene';
import Illustration from './welcome/Illustrations';
import Journey from './welcome/Journey';
import KpiCards, { KpiCopy } from './welcome/KpiScene';
import { useScene } from './welcome/SceneContext';
import Reveal from './welcome/Reveal';
import TradeTerminal from './welcome/TradeTerminal';
import Watchdog from './welcome/Watchdog';
import { World } from './welcome/World';
import './Header.css';
import { DASHBOARD, linkTo } from '../router';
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
    art: 'targets',
    text: 'Share the KPIs from your market-making agreement: spread, depth band and uptime, per exchange and pair.',
  },
  {
    title: 'Continuous monitoring',
    art: 'stream',
    text: 'We stream live order books from the exchanges and sample every pair once a second, around the clock.',
  },
  {
    title: 'Alerts and weekly reports',
    art: 'alerts',
    text: 'Sustained breaches trigger a private Telegram alert. Every week you receive a report with coverage, uptime and an executive summary.',
  },
];

const BENEFITS = [
  {
    title: 'Independent evidence',
    art: 'evidence',
    text: 'Third-party data on your market maker’s performance, ready for performance reviews and contract renewals.',
  },
  {
    title: 'Early warning',
    art: 'early',
    text: 'Know about deteriorating liquidity within minutes, not when your community or an exchange points it out.',
  },
  {
    title: 'Board-ready reporting',
    art: 'board',
    text: 'Clear weekly reports your team, investors and partners can read without digging through raw market data.',
  },
];

const CONTACT_LINKS = [
  CONTACTS.email && { key: 'email', label: 'Email', value: CONTACTS.email, href: `mailto:${CONTACTS.email}`, Icon: FaEnvelope, external: false },
  CONTACTS.linkedin && { key: 'linkedin', label: 'LinkedIn', value: 'Connect on LinkedIn', href: CONTACTS.linkedin, Icon: FaLinkedin, external: true },
  CONTACTS.telegram && { key: 'telegram', label: 'Telegram', value: 'Message on Telegram', href: CONTACTS.telegram, Icon: FaTelegramPlane, external: true },
].filter(Boolean);

const hasContacts = CONTACT_LINKS.length > 0;

const loadFeatures = () => import('./welcome/motionFeatures').then(mod => mod.default);

const HEADLINE = 'Know whether your market maker is delivering'.split(' ');

function HeroCopy() {
  return (
    <div className="welcome-hero__copy">
      <span className="header-logo welcome-logo">
        <span className="logo-crypto">Crypto</span>
        <span className="logo-scan">Scan</span>
      </span>
      <span className="welcome-eyebrow"><Watchdog />Liquidity Watchdog</span>
      <h1 className="welcome-title">
        {HEADLINE.map((word, i) => (
          <span key={word}>
            <span className="welcome-word" style={{ '--i': i }}>{word}</span>
            {i < HEADLINE.length - 1 && ' '}
          </span>
        ))}
      </h1>
      <p className="welcome-lead">
        Independent, around-the-clock monitoring of your token’s liquidity on centralized exchanges.
        We verify spread, depth and uptime against your agreed targets and tell you the moment they slip.
      </p>
      <div className="welcome-actions">
        {hasContacts && <a className="welcome-cta" href="#contacts">Request a pilot</a>}
        <a className="welcome-secondary" {...linkTo(DASHBOARD)}>View live market dashboard</a>
      </div>
    </div>
  );
}

function FlowHero({ stressRef }) {
  const pointerX = useMotionValue(0);
  const pointerY = useMotionValue(0);
  return (
    <section className="welcome-hero">
      <div className="welcome-hero__inner">
        <HeroCopy />
        <div className="welcome-hero__terminal">
          <TradeTerminal pointerX={pointerX} pointerY={pointerY} stressRef={stressRef} withDog />
        </div>
      </div>
    </section>
  );
}

/** Heading plus three illustrated cards; laid out by the journey or by the page flow. */
function CardSection({ id, title, items, numbered }) {
  const scene = useScene();
  const heading = <h2 className="welcome-section-title" id={id}>{title}</h2>;
  const List = numbered ? 'ol' : 'div';
  const cards = (
    <List className={numbered ? 'welcome-steps' : 'welcome-grid'}>
      {items.map((item, i) => (
        <Reveal as={numbered ? 'li' : 'article'} className="welcome-card glow" key={item.title} delay={i * 0.1}>
          <Illustration name={item.art} />
          <h3 className="welcome-card__title">
            {numbered && <span className="welcome-step__num">{i + 1}</span>}
            {item.title}
          </h3>
          <p className="welcome-card__text">{item.text}</p>
        </Reveal>
      ))}
    </List>
  );

  if (!scene) return <section className="welcome-section" aria-labelledby={id}>{heading}{cards}</section>;
  return (
    <section className={`scene-body ${scene.arrived ? 'has-arrived' : ''}`} aria-labelledby={id}>
      <div className="scene-head">{heading}</div>
      <div className="scene-cards">{cards}</div>
    </section>
  );
}

const HowItWorks = () => <CardSection id="how-title" title="How it works" items={STEPS} numbered />;
const Benefits = () => <CardSection id="why-title" title="Why token teams use it" items={BENEFITS} />;

// Positions the border glow of the card under the pointer.
function trackGlow(e) {
  const card = e.target.closest?.('.glow');
  if (!card) return;
  const box = card.getBoundingClientRect();
  card.style.setProperty('--gx', `${e.clientX - box.left}px`);
  card.style.setProperty('--gy', `${e.clientY - box.top}px`);
}

function Contacts() {
  const inJourney = Boolean(useScene());
  // In the journey, Journey places the #contacts anchor at the right scroll position.
  return (
    <section className="welcome-contacts glow" id={inJourney ? undefined : 'contacts'} aria-labelledby="contacts-title">
      <span className="perch"><Watchdog /></span>
      <div className="welcome-contacts__card">
        <h2 className="welcome-section-title" id="contacts-title">Start a pilot</h2>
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
      </div>
    </section>
  );
}

function Footer() {
  return (
    <footer className="welcome-footer">
      <span>© {new Date().getFullYear()} CryptoScan · Liquidity Watchdog</span>
    </footer>
  );
}

// Order matters: it matches the choreography in Journey.jsx.
const SCENES = [
  {
    id: 'home',
    label: 'Home',
    hold: 0.4,
    content: (
      <section className="scene-body">
        <div className="scene-side scene-side--hero"><HeroCopy /></div>
        <span className="welcome-scroll" aria-hidden="true">Scroll to put it on guard</span>
      </section>
    ),
  },
  { id: 'watchdog', label: 'The watchdog', hold: 1.9, content: <GuardCopy /> },
  ...KPIS.map((kpi, i) => ({
    id: `monitor-${kpi.label.toLowerCase()}`,
    label: kpi.label,
    hold: 0.9,
    content: <KpiCopy kpi={kpi} index={i} total={KPIS.length} />,
  })),
  { id: 'how', label: 'How it works', hold: 0.7, content: <HowItWorks /> },
  { id: 'why', label: 'Why teams use it', hold: 0.7, content: <Benefits /> },
  {
    id: hasContacts ? 'contacts' : 'end',
    label: hasContacts ? 'Start a pilot' : 'End',
    hold: 0.2,
    content: <div className="scene-body">{hasContacts && <Contacts />}<Footer /></div>,
  },
];

const renderHud = (visible, alert) => (
  <div className={`hud ${visible ? '' : 'is-hidden'}`}>
    <span className="hud-name">
      <Watchdog alert={alert} />
      Liquidity Watchdog
    </span>
    {hasContacts && <a className="hud-cta" href="#contacts">Request a pilot</a>}
  </div>
);

function FlowPage() {
  const { scrollRef } = useMotionPrefs();
  const { scrollYProgress } = useScroll({ container: scrollRef });
  const stressRef = useRef(0);
  return (
    <>
      <div className="world--flow"><World progress={scrollYProgress} stressRef={stressRef} /></div>
      <FlowHero stressRef={stressRef} />
      <GuardScene />
      <KpiCards
        kpis={KPIS}
        title="What we monitor"
        lead="The three commitments that define healthy liquidity, measured continuously against your own targets."
      />
      <HowItWorks />
      <Benefits />
      {hasContacts && <Contacts />}
      <Footer />
    </>
  );
}

function WelcomePage() {
  const { reduced, scrollRef } = useMotionPrefs();
  const roomy = useMediaQuery('(min-width: 1024px) and (min-height: 680px)');

  return (
    <main className="welcome" ref={scrollRef} onPointerMove={trackGlow}>
      {roomy && !reduced ? <Journey scenes={SCENES} hud={renderHud} /> : <FlowPage />}
    </main>
  );
}

export default function Welcome() {
  const scrollRef = useRef(null);
  return (
    <LazyMotion features={loadFeatures} strict>
      <MotionConfig reducedMotion="user">
        <MotionPrefsProvider scrollRef={scrollRef}>
          <WelcomePage />
        </MotionPrefsProvider>
      </MotionConfig>
    </LazyMotion>
  );
}
