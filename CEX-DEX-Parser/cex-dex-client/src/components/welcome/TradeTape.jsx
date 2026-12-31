export default function TradeTape({ trades }) {
  return (
    <div className="tape">
      {trades.map(t => (
        <div key={t.id} className={`tape-row tape-row--${t.side}`}>
          <span className="tape-side">{t.side === 'buy' ? 'Buy' : 'Sell'}</span>
          <span>{t.price.toFixed(4)}</span>
          <span className="tape-qty">{Math.round(t.qty).toLocaleString('en-US')}</span>
        </div>
      ))}
    </div>
  );
}
