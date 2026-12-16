using System.Globalization;
using System.Security.Claims;
using StockFlow.Application;

internal static class Access
{
    public const string Customer = AccountRoles.Customer;
    public const string Warehouse = AccountRoles.Warehouse;
    public const string Orders = "Orders";
    public const string LoginRateLimit = "LoginRateLimit";

    public static int UserId(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);

    public static OrderActor OrderActor(ClaimsPrincipal user) => new(UserId(user), user.IsInRole(Warehouse));
}
