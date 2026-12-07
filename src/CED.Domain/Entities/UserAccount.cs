using CED.Domain.Common;
using CED.Domain.Enums;

namespace CED.Domain.Entities;

public sealed class UserAccount : Entity
{
    public string Email { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? PasswordHash { get; private set; }
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;

    private UserAccount() { }

    public UserAccount(string email, string displayName, UserRole role)
    {
        UpdateDetails(email, displayName, role);
    }

    public void UpdateDetails(string email, string displayName, UserRole role)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));

        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));

        Email = email.Trim().ToLowerInvariant();
        DisplayName = displayName.Trim();
        Role = role;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        PasswordHash = passwordHash;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Deactivate()
    {
        IsActive = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Activate()
    {
        IsActive = true;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
