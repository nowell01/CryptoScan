import { BASE_PRICE } from './marketSim';
import './OrderBook.css';

const MAX_USD = 2000;
const formatQty = usd => Math.round(usd / BASE_PRICE).toLocaleString('en-US');

function Row({ side, level, index, rowClass, overlay }) {
  return (
    <div className={`ob-row ob-row--${side} ${rowClass?.(side, index) ?? ''}`}>
      <span className="ob-bar" style={{ transform: `scaleX(${Math.min(1, level.usd / MAX_USD)})` }} />
      {overlay?.(side, index)}
      <span className="ob-price">{level.price.toFixed(4)}</span>
      <span className="ob-qty">{formatQty(level.usd)}</span>
      <span className="ob-usd">${Math.round(level.usd).toLocaleString('en-US')}</span>
    </div>
  );
}

export default function OrderBook({ bids, asks, mid, rows = 7, rowClass, overlay, label = 'Mid' }) {
  const rowProps = { rowClass, overlay };
  return (
    <div className="ob">
      <div className="ob-head">
        <span>Price</span><span>Size</span><span>Value</span>
      </div>
      <div className="ob-side">
        {asks.slice(0, rows).map((l, i) => <Row key={i} side="ask" level={l} index={i} {...rowProps} />).reverse()}
      </div>
      <div className="ob-mid">
        <span>{label}</span>
        <strong>${mid.toFixed(4)}</strong>
      </div>
      <div className="ob-side">
        {bids.slice(0, rows).map((l, i) => <Row key={i} side="bid" level={l} index={i} {...rowProps} />)}
      </div>
    </div>
  );
}
