namespace StockFlow
{
    public class Product
    {
        public Product(int id, string name, decimal price, int initialStock)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Product name is required.", nameof(name));
            }

            if (price <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(price), "Price must be greater than zero.");
            }

            if (initialStock < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialStock), "Initial stock cannot be negative.");
            }

            Id = id;
            Name = name;
            Price = price;
            StockCount = initialStock;
        }

        private Product()
        {
        }

        public int Id { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public decimal Price { get; private set; }
        public int StockCount { get; private set; }
        public int ReservedStockCount { get; private set; }
        public int AvailableStockCount => StockCount - ReservedStockCount;

        public void AddStock(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
            }

            StockCount = checked(StockCount + quantity);
        }

        public void RemoveStock(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
            }

            if (quantity > AvailableStockCount)
            {
                throw new InvalidOperationException($"There are only {AvailableStockCount} units available.");
            }

            StockCount -= quantity;
        }

        public void ReserveStock(int quantity)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

            if (quantity > AvailableStockCount)
            {
                throw new InvalidOperationException($"There are only {AvailableStockCount} units available.");
            }

            ReservedStockCount += quantity;
        }

        public void ReleaseReservedStock(int quantity)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

            if (quantity > ReservedStockCount)
            {
                throw new InvalidOperationException($"There are only {ReservedStockCount} units reserved.");
            }

            ReservedStockCount -= quantity;
        }

        public void ConfirmReservedStock(int quantity)
        {
            ReleaseReservedStock(quantity);
            StockCount -= quantity;
        }
    }
}
