import { useState } from 'react';
import { ChevronRight, ClipboardList } from 'lucide-react';
import { formatAmount, formatDate, orderNumber } from './api.js';

export function OrderStatus({ status }) {
  return (
    <span className={`pill status-${status.toLowerCase()}`}>
      <span />
      {status}
    </span>
  );
}

export default function Orders({ orders, onOpen }) {
  const [filter, setFilter] = useState('All');
  const visible = (orders ?? []).filter(
    (order) => filter === 'All' || order.status === filter,
  );

  return (
    <section className="panel">
      <div className="panel-heading">
        <div>
          <h2>Order history</h2>
          <p>Open an order to view its items and available actions.</p>
        </div>
        <span className="count-chip">{orders?.length ?? 0} orders</span>
      </div>
      <div className="tabs" aria-label="Filter by order status">
        {['All', 'Pending', 'Confirmed', 'Cancelled', 'Expired'].map(
          (status) => (
            <button
              type="button"
              className={status === filter ? 'selected' : ''}
              key={status}
              aria-pressed={status === filter}
              onClick={() => setFilter(status)}
            >
              {status}
            </button>
          ),
        )}
      </div>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>Order</th>
              <th>Status</th>
              <th>Items</th>
              <th>Total</th>
              <th>Reservation expires</th>
              <th>
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {visible.map((order) => (
              <tr key={order.id}>
                <td>
                  <button
                    className="product-name"
                    onClick={() => onOpen(order.id)}
                  >
                    <span className="product-symbol">
                      <ClipboardList size={17} />
                    </span>
                    <strong>{orderNumber(order.id)}</strong>
                  </button>
                </td>
                <td data-label="Status">
                  <OrderStatus status={order.status} />
                </td>
                <td data-label="Items">{order.items.length}</td>
                <td className="price numeric" data-label="Order total">
                  {formatAmount(order.total)}
                </td>
                <td data-label="Reservation expires">
                  {formatDate(order.expiresAtUtc)}
                </td>
                <td>
                  <button
                    className="button secondary small"
                    onClick={() => onOpen(order.id)}
                  >
                    View order <ChevronRight size={15} />
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!visible.length && (
        <div className="empty">
          <span className="product-symbol">
            <ClipboardList size={22} />
          </span>
          <strong>
            {orders === null
              ? 'Loading orders…'
              : orders.length
                ? 'No orders with this status'
                : 'No orders yet'}
          </strong>
        </div>
      )}
    </section>
  );
}
