using System.Diagnostics.CodeAnalysis;

namespace StockFlow.Application;

public static class AccountRoles
{
    public const string Customer = "Customer";
    public const string Warehouse = "Warehouse";
}

public sealed record AccountIdentity(int Id, string Username, string Role);

public interface IAccountPasswordHasher
{
    string Hash(StockFlowUser user, string password);
    PasswordCheck Verify(StockFlowUser user, string password);
}

public enum PasswordCheck { Invalid, Valid, RehashNeeded }

public sealed class AccountService(IStockFlowStore store, IAccountPasswordHasher passwords)
{
    public async Task<Outcome<AccountIdentity>> RegisterAsync(Credentials credentials, CancellationToken cancellationToken)
    {
        string? username = credentials.Username?.Trim();
        string? password = credentials.Password;
        if (!Credentials.IsValid(username, password))
            return Outcome<AccountIdentity>.Invalid(Credentials.ValidationMessage);

        StockFlowUser user = NewAccount(username, password, AccountRoles.Customer);
        return await store.TryAddUserAsync(user, cancellationToken)
            ? Outcome<AccountIdentity>.Success(ToIdentity(user))
            : Outcome<AccountIdentity>.Conflict("This username is already in use.");
    }

    public async Task<Outcome<AccountIdentity>> LoginAsync(Credentials credentials, CancellationToken cancellationToken)
    {
        string? username = credentials.Username?.Trim();
        string? password = credentials.Password;
        if (!Credentials.IsValid(username, password))
            return Outcome<AccountIdentity>.Unauthenticated();

        StockFlowUser? user = await store.FindUserAsync(username.ToUpperInvariant(), cancellationToken);
        if (user is null)
            return Outcome<AccountIdentity>.Unauthenticated();

        PasswordCheck verification = passwords.Verify(user, password);
        if (verification == PasswordCheck.Invalid)
            return Outcome<AccountIdentity>.Unauthenticated();
        if (verification == PasswordCheck.RehashNeeded)
        {
            user.PasswordHash = passwords.Hash(user, password);
            await store.SaveChangesAsync(cancellationToken);
        }

        return Outcome<AccountIdentity>.Success(ToIdentity(user));
    }

    public async Task EnsureWarehouseAccountAsync(string? username, string? password, CancellationToken cancellationToken)
    {
        username = username?.Trim();
        if (username is null && password is null)
            return;
        if (!Credentials.IsValid(username, password))
            throw new InvalidOperationException($"Invalid warehouse account configuration. {Credentials.ValidationMessage}");

        await using var transaction = await store.BeginWriteAsync(cancellationToken);
        StockFlowUser? existing = await store.FindUserAsync(username.ToUpperInvariant(), cancellationToken);
        if (existing is not null)
        {
            if (existing.Role != AccountRoles.Warehouse)
                throw new InvalidOperationException("The configured warehouse username is already registered as a customer.");
            return;
        }

        if (!await store.TryAddUserAsync(NewAccount(username, password, AccountRoles.Warehouse), cancellationToken))
            throw new InvalidOperationException("The configured warehouse account could not be created.");
        await transaction.CommitAsync(cancellationToken);
    }

    private StockFlowUser NewAccount(string username, string password, string role)
    {
        StockFlowUser user = new(username, username.ToUpperInvariant(), role);
        user.PasswordHash = passwords.Hash(user, password);
        return user;
    }

    private static AccountIdentity ToIdentity(StockFlowUser user) => new(user.Id, user.Username, user.Role);
}

public sealed record Credentials(string? Username, string? Password)
{
    public const string ValidationMessage =
        "Use a 3–32 character username with letters, digits, underscores or hyphens, and a 12–128 character password.";

    internal static bool IsValid([NotNullWhen(true)] string? username, [NotNullWhen(true)] string? password) =>
        username is { Length: >= 3 and <= 32 } &&
        username.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-') &&
        password is { Length: >= 12 and <= 128 } && !string.IsNullOrWhiteSpace(password);
}
