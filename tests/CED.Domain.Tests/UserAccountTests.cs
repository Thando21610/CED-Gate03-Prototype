using CED.Domain.Entities;
using CED.Domain.Enums;

namespace CED.Domain.Tests;

public class UserAccountTests
{
    [Fact]
    public void NewUserAccount_NormalisesEmailAndTrimsDisplayName()
    {
        var user = new UserAccount(
            " PROVIDER@CED.DEMO ",
            " Demo Provider ",
            UserRole.Provider);

        Assert.Equal("provider@ced.demo", user.Email);
        Assert.Equal("Demo Provider", user.DisplayName);
        Assert.Equal(UserRole.Provider, user.Role);
        Assert.True(user.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankEmail(string? email)
    {
        Assert.Throws<ArgumentException>(
            () => new UserAccount(email!, "Demo User", UserRole.Provider));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankDisplayName(string? displayName)
    {
        Assert.Throws<ArgumentException>(
            () => new UserAccount("user@ced.demo", displayName!, UserRole.Provider));
    }

    [Fact]
    public void Constructor_RejectsUndefinedRole()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new UserAccount("user@ced.demo", "Demo User", (UserRole)999));
    }

    [Fact]
    public void UpdateDetails_UpdatesEmailNameAndRole()
    {
        var user = new UserAccount(
            "provider@ced.demo",
            "Demo Provider",
            UserRole.Provider);

        user.UpdateDetails(
            " REVIEWER@CED.DEMO ",
            " Demo Reviewer ",
            UserRole.Reviewer);

        Assert.Equal("reviewer@ced.demo", user.Email);
        Assert.Equal("Demo Reviewer", user.DisplayName);
        Assert.Equal(UserRole.Reviewer, user.Role);
        Assert.NotNull(user.UpdatedAtUtc);
    }

    [Fact]
    public void Deactivate_SetsAccountInactive()
    {
        var user = new UserAccount(
            "provider@ced.demo",
            "Demo Provider",
            UserRole.Provider);

        user.Deactivate();

        Assert.False(user.IsActive);
        Assert.NotNull(user.UpdatedAtUtc);
    }

    [Fact]
    public void Activate_SetsAccountActive()
    {
        var user = new UserAccount(
            "provider@ced.demo",
            "Demo Provider",
            UserRole.Provider);

        user.Deactivate();
        user.Activate();

        Assert.True(user.IsActive);
        Assert.NotNull(user.UpdatedAtUtc);
    }
}
