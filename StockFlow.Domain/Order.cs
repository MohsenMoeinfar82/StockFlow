namespace StockFlow.Domain
{
    public class Order
    {
        private readonly List<OrderItem> _items = new();

        public Order()
        {
            Items = _items.AsReadOnly();
        }

        public Order(int customerId, DateTime? expiresAtUtc = null) : this()
        {
            CustomerId = customerId;
            ExpiresAtUtc = expiresAtUtc;
        }

        public int Id { get; private set; }
        public int? CustomerId { get; private set; }
        public DateTime? ExpiresAtUtc { get; private set; }
        public OrderStatus Status { get; private set; } = OrderStatus.Pending;
        public IReadOnlyList<OrderItem> Items { get; }
        public decimal Total => _items.Sum(item => item.Quantity * item.UnitPrice);

        public void AddItem(OrderItem item)
        {
            EnsurePending();
            ArgumentNullException.ThrowIfNull(item);

            if (_items.Any(existingItem => existingItem.ProductId == item.ProductId))
            {
                throw new InvalidOperationException("This product is already in the order.");
            }

            _items.Add(item);
        }

        public bool IsDueToExpire(DateTime utcNow) =>
            Status == OrderStatus.Pending && ExpiresAtUtc <= utcNow;

        public void Confirm() => Confirm(DateTime.UtcNow);

        public void Confirm(DateTime utcNow)
        {
            EnsurePending();

            if (IsDueToExpire(utcNow))
            {
                throw new InvalidOperationException("The order reservation has expired.");
            }

            if (_items.Count == 0)
            {
                throw new InvalidOperationException("Add at least one item before confirming the order.");
            }

            Status = OrderStatus.Confirmed;
        }

        public void Cancel()
        {
            EnsurePending();
            Status = OrderStatus.Cancelled;
        }

        public void Expire(DateTime utcNow)
        {
            if (!IsDueToExpire(utcNow))
            {
                throw new InvalidOperationException("Only pending orders past their deadline can expire.");
            }

            Status = OrderStatus.Expired;
        }

        private void EnsurePending()
        {
            if (Status != OrderStatus.Pending)
            {
                throw new InvalidOperationException("Only pending orders can be changed.");
            }
        }
    }
}
