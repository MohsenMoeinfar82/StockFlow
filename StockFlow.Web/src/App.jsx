import { useEffect, useRef, useState } from 'react';
import {
  Activity,
  ArrowRight,
  Boxes,
  CircleAlert,
  ClipboardList,
  Layers3,
  LogIn,
  LogOut,
  Package,
  Plus,
  RefreshCw,
  ShoppingBag,
  Warehouse,
} from 'lucide-react';
import { api, formatAmount, orderNumber } from './api.js';
import Inventory from './Inventory.jsx';
import Orders from './Orders.jsx';
import {
  AuthDialog,
  FormDialog,
  OrderDialog,
  ProductDialog,
} from './Dialogs.jsx';

const tokenKey = 'stockflow.access-token';

export default function App() {
  const [token, setToken] = useState(() => sessionStorage.getItem(tokenKey));
  const [user, setUser] = useState(null);
  const [products, setProducts] = useState(null);
  const [orders, setOrders] = useState(null);
  const [productError, setProductError] = useState('');
  const [orderError, setOrderError] = useState('');
  const [ready, setReady] = useState(false);
  const [revision, setRevision] = useState(0);
  const [page, setPage] = useState('inventory');
  const [cart, setCart] = useState({});
  const [dialog, setDialog] = useState(null);
  const [notice, setNotice] = useState('');
  const [checkoutError, setCheckoutError] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const checkoutInFlight = useRef(false);

  const isWarehouse = user?.role === 'Warehouse';
  const isCustomer = user?.role === 'Customer';
  const refresh = () => setRevision((value) => value + 1);

  useEffect(() => {
    const request = new AbortController();
    api('/products', { signal: request.signal })
      .then((value) => {
        setProducts(value);
        setProductError('');
      })
      .catch((error) => {
        if (!request.signal.aborted) setProductError(error.message);
      })
      .finally(() => {
        if (!request.signal.aborted) setReady(true);
      });
    return () => request.abort();
  }, [revision]);

  useEffect(() => {
    if (!token) return;
    const request = new AbortController();
    const options = { token, signal: request.signal };
    Promise.all([api('/auth/me', options), api('/orders', options)])
      .then(([account, data]) => {
        setUser(account);
        setOrders(data);
        setOrderError('');
      })
      .catch((error) => {
        if (request.signal.aborted) return;
        if (error.status === 401) {
          sessionStorage.removeItem(tokenKey);
          setToken(null);
          setUser(null);
          setOrders(null);
          setCart({});
          setPage('inventory');
          setNotice('Your session expired. Sign in to continue.');
        } else {
          setOrderError(error.message);
        }
      });
    return () => request.abort();
  }, [token, revision]);

  useEffect(() => {
    const timer = setInterval(() => setRevision((value) => value + 1), 30000);
    return () => clearInterval(timer);
  }, []);

  function signIn(accessToken, account) {
    sessionStorage.setItem(tokenKey, accessToken);
    setUser(account);
    setToken(accessToken);
    setDialog(null);
    setNotice(`Signed in as ${account.username}.`);
  }

  function signOut() {
    sessionStorage.removeItem(tokenKey);
    setToken(null);
    setUser(null);
    setOrders(null);
    setOrderError('');
    setCart({});
    setCheckoutError('');
    setPage('inventory');
    setDialog(null);
    setNotice('Signed out.');
  }

  function showOrders() {
    if (!user) {
      setDialog({ kind: 'auth' });
      return;
    }
    setPage('orders');
    refresh();
  }

  function addProduct(product) {
    if (!isCustomer) {
      setDialog({ kind: 'auth' });
      return;
    }
    setCheckoutError('');
    setCart((current) => ({
      ...current,
      [product.id]: Math.min(
        (current[product.id] || 0) + 1,
        product.availableStockCount,
      ),
    }));
  }

  async function submitOrder(event) {
    event.preventDefault();
    if (checkoutInFlight.current || !lines.length || invalidCart || !isCustomer)
      return;
    checkoutInFlight.current = true;
    setSubmitting(true);
    setCheckoutError('');
    try {
      const order = await api('/orders', {
        method: 'POST',
        token,
        body: {
          items: lines.map(({ product, quantity }) => ({
            productId: product.id,
            quantity,
          })),
        },
      });
      setCart({});
      setPage('orders');
      setNotice(`Order ${orderNumber(order.id)} placed. Stock is reserved.`);
      setDialog({ kind: 'order', id: order.id });
    } catch (error) {
      setCheckoutError(error.message);
    } finally {
      checkoutInFlight.current = false;
      setSubmitting(false);
      refresh();
    }
  }

  const catalog = products ?? [];
  const lines = catalog
    .filter((product) => cart[product.id])
    .map((product) => ({ product, quantity: cart[product.id] }));
  const invalidCart =
    lines.length !== Object.keys(cart).length ||
    lines.some(
      ({ product, quantity }) => quantity > product.availableStockCount,
    );
  const cartCount = Object.values(cart).reduce(
    (sum, quantity) => sum + quantity,
    0,
  );
  const cartTotal = lines.reduce(
    (sum, line) => sum + line.product.price * line.quantity,
    0,
  );
  const statistics = [
    {
      title: 'Products',
      value: catalog.length,
      icon: Boxes,
      tone: 'blue',
      note: 'Active items in the catalog',
    },
    {
      title: 'Units on hand',
      value: catalog.reduce((sum, product) => sum + product.stockCount, 0),
      icon: Warehouse,
      tone: 'teal',
      note: 'Total physical stock',
    },
    {
      title: 'Available units',
      value: catalog.reduce(
        (sum, product) => sum + product.availableStockCount,
        0,
      ),
      icon: Package,
      tone: 'green',
      note: 'Ready to order',
    },
    {
      title: 'Reserved units',
      value: catalog.reduce(
        (sum, product) => sum + product.reservedStockCount,
        0,
      ),
      icon: ClipboardList,
      tone: 'amber',
      note: 'Held by pending orders',
    },
  ];

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-icon">
            <Layers3 size={22} />
          </div>
          <div>
            StockFlow<small>Inventory & orders</small>
          </div>
        </div>
        <div className="navigation">
          <div className="navigation-label">Workspace</div>
          <button
            type="button"
            className={`nav-link ${page === 'inventory' ? 'active' : ''}`}
            aria-current={page === 'inventory' ? 'page' : undefined}
            onClick={() => setPage('inventory')}
          >
            <Boxes size={18} /> Inventory
          </button>
          <button
            type="button"
            className={`nav-link ${page === 'orders' ? 'active' : ''}`}
            aria-current={page === 'orders' ? 'page' : undefined}
            onClick={showOrders}
          >
            <ClipboardList size={18} /> {isWarehouse ? 'Orders' : 'My orders'}
          </button>
        </div>
        <div className="sidebar-footer">
          <div className="sidebar-avatar">
            {user ? (
              user.username.slice(0, 2).toUpperCase()
            ) : (
              <LogIn size={17} />
            )}
          </div>
          <div>
            <strong>{user?.username || 'Guest'}</strong>
            <small>
              {isWarehouse
                ? 'Warehouse'
                : isCustomer
                  ? 'Customer'
                  : 'Public catalog'}
            </small>
          </div>
        </div>
      </aside>

      <div className="workspace">
        <header className="topbar">
          <div className="breadcrumb">
            <span>Workspace</span>
            <span className="separator">/</span>
            <strong>{page === 'orders' ? 'Orders' : 'Inventory'}</strong>
          </div>
          <div className="top-actions">
            <span
              className={`server-status ${productError ? 'offline' : products ? 'online' : ''}`}
            >
              <span />
              {productError
                ? 'API offline'
                : products
                  ? 'API connected'
                  : 'Connecting'}
            </span>
            {isCustomer && cartCount > 0 && (
              <button
                className="button secondary cart-link"
                onClick={() => {
                  setPage('inventory');
                  requestAnimationFrame(() =>
                    document
                      .getElementById('cart')
                      ?.scrollIntoView({ block: 'center', behavior: 'smooth' }),
                  );
                }}
              >
                <ShoppingBag size={16} /> {cartCount}
              </button>
            )}
            {user ? (
              <button className="button secondary" onClick={signOut}>
                <LogOut size={16} /> Sign out
              </button>
            ) : (
              <button
                className="button secondary"
                onClick={() => setDialog({ kind: 'auth' })}
              >
                <LogIn size={16} /> Sign in
              </button>
            )}
          </div>
        </header>

        <main className="main-content">
          <div className="page-heading">
            <div>
              <h1>
                {page === 'orders'
                  ? isWarehouse
                    ? 'Orders'
                    : 'My orders'
                  : 'Inventory'}
              </h1>
              <p>
                {page === 'orders'
                  ? 'Track reservations and order status.'
                  : 'Browse products and see what’s available to order.'}
              </p>
            </div>
            <div className="heading-actions">
              <button className="button secondary" onClick={refresh}>
                <RefreshCw size={16} /> Refresh
              </button>
              {isWarehouse && page === 'inventory' && (
                <button
                  className="button primary"
                  onClick={() => setDialog({ kind: 'create' })}
                >
                  <Plus size={18} /> Add product
                </button>
              )}
            </div>
          </div>

          {notice && (
            <div className="banner success" role="status">
              <Activity size={18} />
              {notice}
              <button
                className="text-button"
                onClick={() => setNotice('')}
                aria-label="Dismiss message"
              >
                ×
              </button>
            </div>
          )}
          {productError && (
            <div className="banner error" role="alert">
              <CircleAlert size={18} />
              {productError}
              <button className="text-button" onClick={refresh}>
                Retry
              </button>
            </div>
          )}
          {orderError && (
            <div className="banner error" role="alert">
              <CircleAlert size={18} />
              {orderError}
              <button className="text-button" onClick={refresh}>
                Retry
              </button>
            </div>
          )}

          {page === 'inventory' ? (
            <>
              <div className="stats-grid">
                {statistics.map(({ title, value, icon: Icon, tone, note }) => (
                  <article key={title} className="stat-card">
                    <span className={`stat-icon ${tone}`}>
                      <Icon size={20} />
                    </span>
                    <div className="stat-label">{title}</div>
                    <strong>
                      {products ? value.toLocaleString('en') : '—'}
                    </strong>
                    <small>{note}</small>
                  </article>
                ))}
              </div>
              <Inventory
                products={catalog}
                loading={!ready}
                isWarehouse={isWarehouse}
                onAdd={addProduct}
                onOpen={(id) => setDialog({ kind: 'product', id })}
                onAdjust={(product) => setDialog({ kind: 'adjust', product })}
              />
              {isCustomer && cartCount > 0 && (
                <form
                  className="panel cart-panel"
                  id="cart"
                  onSubmit={submitOrder}
                >
                  <div className="panel-heading">
                    <div>
                      <h2>Order cart</h2>
                      <p>Stock is reserved after you place the order.</p>
                    </div>
                    <ShoppingBag size={22} />
                  </div>
                  {lines.map(({ product, quantity }) => (
                    <div className="cart-row" key={product.id}>
                      <div>
                        <strong>{product.name}</strong>
                        <small>
                          {formatAmount(product.price)} per unit ·{' '}
                          {product.availableStockCount} available
                        </small>
                      </div>
                      <label
                        className="visually-hidden"
                        htmlFor={`quantity-${product.id}`}
                      >
                        Quantity for {product.name}
                      </label>
                      <input
                        id={`quantity-${product.id}`}
                        type="number"
                        min="1"
                        max={Math.max(1, product.availableStockCount)}
                        value={quantity}
                        onChange={(event) => {
                          setCheckoutError('');
                          setCart((current) => ({
                            ...current,
                            [product.id]: Math.max(
                              1,
                              Number(event.target.value) || 1,
                            ),
                          }));
                        }}
                      />
                      <button
                        type="button"
                        className="text-button"
                        onClick={() =>
                          setCart((current) => {
                            const next = { ...current };
                            delete next[product.id];
                            return next;
                          })
                        }
                      >
                        Remove
                      </button>
                    </div>
                  ))}
                  {invalidCart && (
                    <p className="inline-error" role="alert">
                      Stock changed. Update your quantities or clear the cart.
                    </p>
                  )}
                  {checkoutError && (
                    <p className="inline-error" role="alert">
                      {checkoutError}
                    </p>
                  )}
                  <div className="cart-total">
                    <button
                      type="button"
                      className="text-button"
                      onClick={() => {
                        setCart({});
                        setCheckoutError('');
                      }}
                    >
                      Clear cart
                    </button>
                    <span>
                      <small>ORDER TOTAL</small>
                      <strong>{formatAmount(cartTotal)}</strong>
                    </span>
                    <button
                      className="button primary"
                      disabled={submitting || invalidCart || !lines.length}
                    >
                      {submitting ? 'Placing order…' : 'Place order'}
                      <ArrowRight size={17} />
                    </button>
                  </div>
                </form>
              )}
            </>
          ) : (
            <Orders
              orders={orders}
              onOpen={(id) => setDialog({ kind: 'order', id })}
            />
          )}
        </main>
      </div>

      {dialog?.kind === 'auth' && (
        <AuthDialog onClose={() => setDialog(null)} onSignIn={signIn} />
      )}
      {dialog?.kind === 'create' && (
        <FormDialog
          token={token}
          onClose={() => setDialog(null)}
          onSaved={(message) => {
            setDialog(null);
            setNotice(message);
            refresh();
          }}
        />
      )}
      {dialog?.kind === 'adjust' && (
        <FormDialog
          product={dialog.product}
          token={token}
          onClose={() => setDialog(null)}
          onSaved={(message) => {
            setDialog(null);
            setNotice(message);
            refresh();
          }}
        />
      )}
      {dialog?.kind === 'product' && (
        <ProductDialog
          id={dialog.id}
          onClose={() => setDialog(null)}
          onAction={(product) => {
            if (isWarehouse) setDialog({ kind: 'adjust', product });
            else if (isCustomer) {
              setDialog(null);
              addProduct(product);
            } else setDialog({ kind: 'auth' });
          }}
          isWarehouse={isWarehouse}
          isCustomer={isCustomer}
        />
      )}
      {dialog?.kind === 'order' && (
        <OrderDialog
          id={dialog.id}
          token={token}
          isWarehouse={isWarehouse}
          products={catalog}
          revision={revision}
          onClose={() => setDialog(null)}
          onChanged={(message) => {
            if (message) setNotice(message);
            refresh();
          }}
        />
      )}
    </div>
  );
}
