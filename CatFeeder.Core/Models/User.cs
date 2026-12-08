namespace CatFeeder.Core.Models;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Login { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public string PasswordSalt { get; set; } = string.Empty;
}
