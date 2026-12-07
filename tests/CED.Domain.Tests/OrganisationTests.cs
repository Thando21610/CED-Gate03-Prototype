using CED.Domain.Entities;

namespace CED.Domain.Tests;

public class OrganisationTests
{
    [Fact]
    public void NewOrganisation_SetsDetailsAndDefaultsToActive()
    {
        var organisation = new Organisation(" demo-utility ", " Simulated Energy Utility ");

        Assert.Equal("DEMO-UTILITY", organisation.Code);
        Assert.Equal("Simulated Energy Utility", organisation.Name);
        Assert.True(organisation.IsActive);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankCode(string? code)
    {
        Assert.Throws<ArgumentException>(
            () => new Organisation(code!, "Test Organisation"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RejectsBlankName(string? name)
    {
        Assert.Throws<ArgumentException>(
            () => new Organisation("TEST", name!));
    }

    [Fact]
    public void UpdateDetails_TrimsAndUpdatesName()
    {
        var organisation = new Organisation("TEST", "Original Name");

        organisation.UpdateDetails(" Updated Name ");

        Assert.Equal("Updated Name", organisation.Name);
        Assert.NotNull(organisation.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateDetails_RejectsBlankName(string? name)
    {
        var organisation = new Organisation("TEST", "Original Name");

        Assert.Throws<ArgumentException>(
            () => organisation.UpdateDetails(name!));
    }

    [Fact]
    public void Deactivate_SetsOrganisationInactive()
    {
        var organisation = new Organisation("TEST", "Test Organisation");

        organisation.Deactivate();

        Assert.False(organisation.IsActive);
        Assert.NotNull(organisation.UpdatedAtUtc);
    }

    [Fact]
    public void Activate_SetsOrganisationActive()
    {
        var organisation = new Organisation("TEST", "Test Organisation");
        organisation.Deactivate();

        organisation.Activate();

        Assert.True(organisation.IsActive);
        Assert.NotNull(organisation.UpdatedAtUtc);
    }
}
