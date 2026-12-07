using CED.Domain.Enums;

namespace CED.Domain.Tests;

public class UserRoleTests
{
    [Fact]
    public void UserRole_ContainsExpectedRolesAndValues()
    {
        Assert.Equal(1, (int)UserRole.Provider);
        Assert.Equal(2, (int)UserRole.Reviewer);
        Assert.Equal(3, (int)UserRole.Approver);
        Assert.Equal(4, (int)UserRole.Administrator);
    }

    [Fact]
    public void UserRole_HasExactlyFourDefinedValues()
    {
        Assert.Equal(4, Enum.GetValues<UserRole>().Length);
    }
}
