import { useEffect, useRef, useState } from 'react';
import { ArrowRight, Box, X } from 'lucide-react';
import { api, formatAmount, formatDate, orderNumber } from './api.js';
import { OrderStatus } from './Orders.jsx';

function Modal({ title, description, children, onClose, busy = false }) {
  const element = useRef(null);
  useEffect(() => {
    const dialog = element.current;
    dialog.showModal();
    return () => dialog.close();
  }, []);

  return (
    <dialog
      ref={element}
      className="modal"
      aria-labelledby="dialog-title"
      onCancel={(event) => {
        event.preventDefault();
        if (!busy) onClose();
      }}
    >
      <div className="modal-heading">
        <div>
          <h2 id="dialog-title">{title}</h2>
          {description && <p>{description}</p>}
        </div>
        <button
          type="button"
          className="icon-button"
          onClick={onClose}
          disabled={busy}
          aria-label="Close dialog"
        >
          <X size={20} />
        </button>
      </div>
      {children}
    </dialog>
  );
}

export function AuthDialog({ onClose, onSignIn }) {
  const [register, setRegister] = useState(false);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit(event) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setError('');
    const form = new FormData(event.currentTarget);
    const body = {
      username: String(form.get('username')).trim(),
      password: String(form.get('password')),
    };
    try {
      if (register) {
        await api('/auth/register', { method: 'POST', body });
        setRegister(false);
      }
      const { accessToken } = await api('/auth/login', {
        method: 'POST',
        body,
      });
      onSignIn(accessToken, await api('/auth/me', { token: accessToken }));
    } catch (failure) {
      setError(
        failure.status === 401
          ? 'Check your username and password and try again.'
          : failure.message,
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={register ? 'Create a customer account' : 'Sign in to StockFlow'}
      description={
        register
          ? 'Register to place and manage your orders.'
          : 'Use your customer or warehouse account.'
      }
      onClose={onClose}
      busy={busy}
    >
      <form className="dialog-form" onSubmit={submit}>
        <label>
          Username
          <input
            name="username"
            autoComplete="username"
            required
            minLength={3}
            maxLength={32}
            pattern="[A-Za-z0-9_\-]+"
          />
        </label>
        <label>
          Password
          <input
            name="password"
            type="password"
            autoComplete={register ? 'new-password' : 'current-password'}
            required
            minLength={12}
            maxLength={128}
          />
        </label>
        {register && (
          <p className="help">Use at least 12 characters for your password.</p>
        )}
        {error && (
          <p className="inline-error" role="alert">
            {error}
          </p>
        )}
        <button className="button primary wide" disabled={busy}>
          {busy ? 'Please wait…' : register ? 'Create account' : 'Sign in'}
          <ArrowRight size={17} />
        </button>
        <button
          type="button"
          className="text-button wide"
          onClick={() => {
            setRegister(!register);
            setError('');
          }}
          disabled={busy}
        >
          {register ? 'I already have an account' : 'Create a customer account'}
        </button>
      </form>
    </Modal>
  );
}

export function FormDialog({ product, token, onClose, onSaved }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [direction, setDirection] = useState('add');

  async function submit(event) {
    event.preventDefault();
    if (busy) return;
    const values = new FormData(event.currentTarget);
    const body = product
      ? {
          delta:
            Number(values.get('quantity')) * (direction === 'add' ? 1 : -1),
        }
      : {
          name: values.get('name').trim(),
          price: Number(values.get('price')),
          initialStock: Number(values.get('initialStock')),
        };
    setBusy(true);
    setError('');
    try {
      const result = await api(
        product ? `/products/${product.id}/stock` : '/products',
        { method: 'POST', token, body },
      );
      onSaved(
        product
          ? `Stock updated for ${result.name}.`
          : `${result.name} added to inventory.`,
      );
    } catch (failure) {
      setError(failure.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      title={product ? 'Adjust stock' : 'Add product'}
      description={
        product
          ? `${product.name} · ${product.availableStockCount} units available`
          : 'Create a new item in the inventory catalog.'
      }
      onClose={onClose}
      busy={busy}
    >
      <form className="dialog-form" onSubmit={submit}>
        {product ? (
          <>
            <label>
              Adjustment
              <select
                value={direction}
                onChange={(event) => setDirection(event.target.value)}
              >
                <option value="add">Add units</option>
                <option value="remove" disabled={!product.availableStockCount}>
                  Remove units
                </option>
              </select>
            </label>
            <label>
              Quantity
              <input
                name="quantity"
                type="number"
                min="1"
                max={
                  direction === 'remove'
                    ? product.availableStockCount
                    : 2147483647 - product.stockCount
                }
                required
              />
            </label>
          </>
        ) : (
          <>
            <label>
              Product name
              <input name="name" required />
            </label>
            <label>
              Unit price
              <input
                name="price"
                type="number"
                min="0.01"
                step="0.01"
                required
              />
            </label>
            <label>
              Initial stock
              <input
                name="initialStock"
                type="number"
                min="0"
                max="2147483647"
                defaultValue="0"
                required
              />
            </label>
          </>
        )}
        {error && (
          <p className="inline-error" role="alert">
            {error}
          </p>
        )}
        <button className="button primary wide" disabled={busy}>
          {busy ? 'Saving…' : product ? 'Save adjustment' : 'Add product'}
        </button>
      </form>
    </Modal>
  );
}

function useDetail(path, token, refresh = 0) {
  const [data, setData] = useState(null);
  const [error, setError] = useState('');
  useEffect(() => {
    const request = new AbortController();
    api(path, { token, signal: request.signal })
      .then((result) => {
        setData(result);
        setError('');
      })
      .catch((failure) => {
        if (!request.signal.aborted) setError(failure.message);
      });
    return () => request.abort();
  }, [path, token, refresh]);
  return { data, error, setData };
}

export function ProductDialog({
  id,
  onClose,
  onAction,
  isWarehouse,
  isCustomer,
}) {
  const { data: product, error } = useDetail(`/products/${id}`);
  return (
    <Modal
      title={product?.name || 'Product details'}
      description={`Product #${id}`}
      onClose={onClose}
    >
      {error ? (
        <p className="inline-error" role="alert">
          {error}
        </p>
      ) : !product ? (
        <p>Loading product…</p>
      ) : (
        <>
          <div className="item-detail">
            <span className="product-symbol">
              <Box size={21} />
            </span>
            <div>
              <small>Unit price</small>
              <strong>{formatAmount(product.price)}</strong>
            </div>
          </div>
          <dl className="detail-grid">
            <div>
              <dt>On hand</dt>
              <dd>{product.stockCount}</dd>
            </div>
            <div>
              <dt>Reserved</dt>
              <dd>{product.reservedStockCount}</dd>
            </div>
            <div>
              <dt>Available</dt>
              <dd>{product.availableStockCount}</dd>
            </div>
          </dl>
          <button
            className="button primary wide"
            onClick={() => onAction(product)}
            disabled={!isWarehouse && product.availableStockCount === 0}
          >
            {isWarehouse
              ? 'Adjust stock'
              : isCustomer
                ? 'Add to cart'
                : 'Sign in to order'}
          </button>
        </>
      )}
    </Modal>
  );
}

export function OrderDialog({
  id,
  token,
  products,
  isWarehouse,
  revision,
  onClose,
  onChanged,
}) {
  const [refresh, setRefresh] = useState(0);
  const {
    data: order,
    error: loadError,
    setData,
  } = useDetail(`/orders/${id}`, token, refresh + revision);
  const [error, setError] = useState('');
  const [action, setAction] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit() {
    if (!action || busy) return;
    setError('');
    setBusy(true);
    try {
      const completed = await api(`/orders/${id}/${action}`, {
        method: 'POST',
        token,
      });
      setData(completed);
      onChanged(`Order ${orderNumber(id)} ${completed.status.toLowerCase()}.`);
    } catch (failure) {
      setError(failure.message);
      setRefresh((value) => value + 1);
      onChanged();
    } finally {
      setBusy(false);
      setAction('');
    }
  }

  return (
    <Modal
      title={`Order ${orderNumber(id)}`}
      description={
        order?.expiresAtUtc
          ? `Reservation deadline · ${formatDate(order.expiresAtUtc)}`
          : undefined
      }
      onClose={onClose}
      busy={busy}
    >
      {loadError ? (
        <p className="inline-error" role="alert">
          {loadError}
        </p>
      ) : !order ? (
        <p>Loading order…</p>
      ) : (
        <>
          <OrderStatus status={order.status} />
          <ul className="order-items">
            {order.items.map((item) => (
              <li key={item.productId}>
                <div>
                  <strong>
                    {products.find((product) => product.id === item.productId)
                      ?.name || `Product #${item.productId}`}
                  </strong>
                  <small>
                    {item.quantity} × {formatAmount(item.unitPrice)}
                  </small>
                </div>
                <strong>{formatAmount(item.quantity * item.unitPrice)}</strong>
              </li>
            ))}
          </ul>
          <div className="order-total">
            <span>Order total</span>
            <strong>{formatAmount(order.total)}</strong>
          </div>
          {error && (
            <p className="inline-error" role="alert">
              {error}
            </p>
          )}
          {order.status === 'Pending' && (
            <div className="dialog-actions">
              {action ? (
                <>
                  <p>
                    {action === 'confirm'
                      ? 'Confirm this order and deduct the reserved units?'
                      : 'Cancel this order and return reserved units to available stock?'}
                  </p>
                  <button
                    className="button secondary"
                    onClick={() => setAction('')}
                    disabled={busy}
                  >
                    Back
                  </button>
                  <button
                    className={`button ${action === 'cancel' ? 'danger' : 'primary'}`}
                    onClick={submit}
                    disabled={busy}
                  >
                    {busy
                      ? 'Saving…'
                      : action === 'cancel'
                        ? 'Yes, cancel order'
                        : 'Yes, confirm order'}
                  </button>
                </>
              ) : (
                <>
                  <button
                    className="button secondary"
                    onClick={() => setAction('cancel')}
                  >
                    Cancel order
                  </button>
                  {isWarehouse && (
                    <button
                      className="button primary"
                      onClick={() => setAction('confirm')}
                    >
                      Confirm order
                    </button>
                  )}
                </>
              )}
            </div>
          )}
        </>
      )}
    </Modal>
  );
}
