using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using CatFeeder.Core.Models;
using CatFeeder.Core.Security;

namespace CatFeeder.Core.Services;

public sealed record LoginResult(bool Success, User? User, string Message);

public sealed class AccountService
{
    private static readonly Regex LoginPattern = new(
        @"^[\p{L}\p{N}_.-]{3,30}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly AppState _state;
    private readonly JournalService _journal;

    public AccountService(AppState state, JournalService journal)
    {
        _state = state;
        _journal = journal;
    }

    public LoginResult Login(string login, string password)
    {
        var normalizedLogin = (login ?? string.Empty).Trim();
        var user = _state.Users.FirstOrDefault(candidate =>
            string.Equals(candidate.Login, normalizedLogin, StringComparison.OrdinalIgnoreCase));

        if (user is null || !PasswordHasher.Verify(password ?? string.Empty, user.PasswordHash, user.PasswordSalt))
        {
            _journal.Append(
                null,
                null,
                LogActions.Login,
                $"Отказ: неверный логин или пароль (логин: {normalizedLogin}).");
            return new LoginResult(false, null, "Неверный логин или пароль.");
        }

        _journal.Append(
            user,
            null,
            LogActions.Login,
            $"Успешный вход. Роль: {DisplayNames.Role(user.Role)}.");

        return new LoginResult(true, user, "Вход выполнен.");
    }

    public void Logout(User user, string reason = "")
    {
        var suffix = string.IsNullOrWhiteSpace(reason) ? string.Empty : $". {reason}";
        _journal.Append(user, null, LogActions.Logout, $"Выход из системы{suffix}.");
    }

    public User RegisterOwner(User actor, string login, string displayName, string password)
    {
        if (actor.Role != UserRole.Administrator)
        {
            Deny(actor, LogActions.RegisterOwner, "Отказ: регистрировать владельцев может только администратор.");
        }

        var normalizedLogin = (login ?? string.Empty).Trim();
        var normalizedName = (displayName ?? string.Empty).Trim();

        if (!LoginPattern.IsMatch(normalizedLogin))
        {
            Deny(
                actor,
                LogActions.RegisterOwner,
                "Отказ: логин должен содержать 3–30 букв, цифр, точек, дефисов или подчёркиваний.");
        }

        if (normalizedName.Length is < 1 or > 80)
        {
            Deny(actor, LogActions.RegisterOwner, "Отказ: имя должно содержать от 1 до 80 символов.");
        }

        if (password is null || password.Length is < 4 or > 128)
        {
            Deny(actor, LogActions.RegisterOwner, "Отказ: пароль должен содержать от 4 до 128 символов.");
        }

        if (_state.Users.Any(user =>
                string.Equals(user.Login, normalizedLogin, StringComparison.OrdinalIgnoreCase)))
        {
            Deny(actor, LogActions.RegisterOwner, $"Отказ: логин «{normalizedLogin}» уже занят.");
        }

        var (hash, salt) = PasswordHasher.Create(password);
        var owner = new User
        {
            Login = normalizedLogin,
            DisplayName = normalizedName,
            Role = UserRole.Owner,
            PasswordHash = hash,
            PasswordSalt = salt
        };

        _state.Users.Add(owner);
        _journal.Append(
            actor,
            null,
            LogActions.RegisterOwner,
            $"Зарегистрирован владелец «{owner.DisplayName}» (логин: {owner.Login}).");

        return owner;
    }

    public IReadOnlyList<User> GetAllUsers(User actor)
    {
        if (actor.Role != UserRole.Administrator)
        {
            Deny(actor, LogActions.RegisterOwner, "Отказ: список пользователей доступен только администратору.");
        }

        return _state.Users
            .OrderBy(user => user.Role)
            .ThenBy(user => user.DisplayName)
            .ToList();
    }

    public IReadOnlyList<User> GetOwners()
    {
        return _state.Users
            .Where(user => user.Role == UserRole.Owner)
            .OrderBy(user => user.DisplayName)
            .ToList();
    }

    [DoesNotReturn]
    private void Deny(User actor, string action, string message)
    {
        _journal.Append(actor, null, action, message);
        throw new DomainException(message);
    }
}
