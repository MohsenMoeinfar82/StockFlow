import { useState } from 'react';
import {
  Box,
  ChevronDown,
  ChevronRight,
  Minus,
  Plus,
  Search,
  SlidersHorizontal,
} from 'lucide-react';
import { formatAmount } from './api.js';

export default function Inventory({
  products,
  loading,
  isWarehouse,
  onAdd,
  onOpen,
  onAdjust,
}) {
  const [query, setQuery] = useState('');
  const [filter, setFilter] = useState('all');
  const term = query.trim().toLowerCase();
  const visible = products.filter((product) => {
    const matchesText =
      product.name.toLowerCase().includes(term) || String(product.id) === term;
    const matchesStock =
      filter === 'all' ||
      (filter === 'available'
        ? product.availableStockCount > 0
        : product.availableStockCount === 0);
    return matchesText && matchesStock;
  });

  return (
    <section className="panel" aria-labelledby="catalog-heading">
      <div className="panel-heading">
        <div>
          <h2 id="catalog-heading">Product catalog</h2>
          <p>Live stock counts from the warehouse.</p>
        </div>
        <span className="count-chip">
          {products.length} {products.length === 1 ? 'product' : 'products'}
        </span>
      </div>
      <div className="table-tools">
        <label className="search-box">
          <Search size={17} />
          <input
            placeholder="Search products…"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            aria-label="Search products"
          />
        </label>
        <label className="select-box">
          <SlidersHorizontal size={15} />
          <select
            aria-label="Filter stock"
            value={filter}
            onChange={(event) => setFilter(event.target.value)}
          >
            <option value="all">All stock</option>
            <option value="available">In stock</option>
            <option value="out">Out of stock</option>
          </select>
          <ChevronDown size={14} />
        </label>
      </div>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>Product</th>
              <th>Unit price</th>
              <th>On hand</th>
              <th>Reserved</th>
              <th>Available</th>
              <th>
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {visible.map((product) => (
              <tr key={product.id}>
                <td>
                  <button
                    className="product-name"
                    onClick={() => onOpen(product.id)}
                  >
                    <span className="product-symbol">
                      <Box size={18} />
                    </span>
                    <span>
                      <strong>{product.name}</strong>
                      <small>Product #{product.id}</small>
                    </span>
                  </button>
                </td>
                <td className="numeric price" data-label="Unit price">
                  {formatAmount(product.price)}
                </td>
                <td className="numeric" data-label="On hand">
                  {product.stockCount}
                </td>
                <td className="numeric" data-label="Reserved">
                  {product.reservedStockCount || (
                    <Minus size={13} aria-label="0" />
                  )}
                </td>
                <td data-label="Available">
                  <span
                    className={`pill ${product.availableStockCount > 0 ? 'available' : 'unavailable'}`}
                  >
                    <span />
                    {product.availableStockCount > 0
                      ? `${product.availableStockCount} in stock`
                      : 'Out of stock'}
                  </span>
                </td>
                <td>
                  <div className="row-actions">
                    {isWarehouse ? (
                      <button
                        className="button secondary small"
                        onClick={() => onAdjust(product)}
                      >
                        Adjust stock
                      </button>
                    ) : (
                      <button
                        className="button secondary small"
                        disabled={product.availableStockCount < 1}
                        onClick={() => onAdd(product)}
                        aria-label={`Add ${product.name} to cart`}
                      >
                        <Plus size={15} /> Add
                      </button>
                    )}
                    <button
                      className="icon-button"
                      onClick={() => onOpen(product.id)}
                      aria-label={`View ${product.name}`}
                    >
                      <ChevronRight size={17} />
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {!visible.length && (
        <div className="empty">
          <span className="product-symbol">
            <Box size={21} />
          </span>
          <strong>
            {loading
              ? 'Loading products…'
              : products.length
                ? 'No matching products'
                : 'No products to display'}
          </strong>
          {products.length > 0 && (
            <p>Try a different search or stock filter.</p>
          )}
        </div>
      )}
      {!!visible.length && (
        <div className="panel-footer">
          Showing {visible.length} of {products.length} products
        </div>
      )}
    </section>
  );
}
