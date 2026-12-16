namespace StockFlow.Domain
{
    public class OrderItem
    {
        public OrderItem(int productId, int quantity, decimal unitPrice)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
            }

            if (unitPrice <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price must be greater than zero.");
            }

            ProductId = productId;
            Quantity = quantity;
            UnitPrice = unitPrice;
        }

        public int ProductId { get; private set; }
        public int Quantity { get; private set; }
        public decimal UnitPrice { get; private set; }
    }
}
