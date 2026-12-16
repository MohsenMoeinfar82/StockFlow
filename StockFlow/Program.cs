using StockFlow;
using StockFlow.Domain;

public class Program
{
    static void Main()
    {
        Product product = new(id: 1, name: "Notebook", price: 4.50m, initialStock: 5);
        Console.WriteLine($"Initial stock for {product.Name}: {product.StockCount}");

        product.RemoveStock(3);
        Console.WriteLine($"Stock after removing 3: {product.StockCount}");

        try
        {
            product.RemoveStock(4);
        }
        catch (InvalidOperationException exception)
        {
            Console.WriteLine($"Could not remove 4 units. {exception.Message}");
        }

        Console.WriteLine($"Stock after rejected removal: {product.StockCount}");

        try
        {
            product.AddStock(-1);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Console.WriteLine($"Could not add a negative quantity. {exception.Message}");
        }

        Console.WriteLine($"Final stock: {product.StockCount}");

        DemonstrateOrder();
    }

    private static void DemonstrateOrder()
    {
        Order order = new();
        order.AddItem(new OrderItem(productId: 1, quantity: 2, unitPrice: 10m));
        order.AddItem(new OrderItem(productId: 2, quantity: 3, unitPrice: 5m));
        Console.WriteLine($"Order total: {order.Total}");

        order.Confirm();
        Console.WriteLine($"Order status: {order.Status}");

        try
        {
            order.AddItem(new OrderItem(productId: 3, quantity: 1, unitPrice: 4m));
        }
        catch (InvalidOperationException exception)
        {
            Console.WriteLine($"Could not add an order item. {exception.Message}");
        }

        Console.WriteLine($"Order item count: {order.Items.Count}");
    }
}
