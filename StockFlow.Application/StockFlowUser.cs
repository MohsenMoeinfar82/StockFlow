public sealed class StockFlowUser(string username, string normalizedUsername, string role)
{
    public int Id { get; private set; }
    public string Username { get; private set; } = username;
    public string NormalizedUsername { get; private set; } = normalizedUsername;
    public string Role { get; private set; } = role;
    public string PasswordHash { get; set; } = string.Empty;
}
