using CED.Domain.Common;
using CED.Domain.Enums;

namespace CED.Domain.Entities;

public sealed class OrganisationUserAssignment : Entity
{
    private OrganisationUserAssignment() { }

    public OrganisationUserAssignment(
        Guid userAccountId,
        Guid organisationId,
        UserRole role)
    {
        if (userAccountId == Guid.Empty)
            throw new ArgumentException("User account is required.", nameof(userAccountId));

        if (organisationId == Guid.Empty)
            throw new ArgumentException("Organisation is required.", nameof(organisationId));

        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));

        UserAccountId = userAccountId;
        OrganisationId = organisationId;
        Role = role;
        IsActive = true;
    }

    public Guid UserAccountId { get; private set; }
    public Guid OrganisationId { get; private set; }
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }

    public void ChangeRole(UserRole role)
    {
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));

        Role = role;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Deactivate()
    {
        if (!IsActive)
            return;

        IsActive = false;
        MarkUpdated(DateTimeOffset.UtcNow);
    }

    public void Activate()
    {
        if (IsActive)
            return;

        IsActive = true;
        MarkUpdated(DateTimeOffset.UtcNow);
    }
}
