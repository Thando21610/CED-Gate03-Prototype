using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CED.Api.Security;
using CED.Domain.Entities;
using CED.Domain.Enums;
using Microsoft.Extensions.Options;

namespace CED.Api.Tests;

public sealed class SecurityTests
{
    [Fact]
    public void PasswordHasher_VerifiesCorrectPassword()
    {
        var hash = PasswordHasher.Hash("Test-password-2026!");

        Assert.NotEqual("Test-password-2026!", hash);
        Assert.True(PasswordHasher.Verify("Test-password-2026!", hash));
    }

    [Fact]
    public void PasswordHasher_RejectsIncorrectPasswordAndMalformedHash()
    {
        var hash = PasswordHasher.Hash("Test-password-2026!");

        Assert.False(PasswordHasher.Verify("incorrect-password", hash));
        Assert.False(PasswordHasher.Verify("anything", "not-a-valid-hash"));
        Assert.False(PasswordHasher.Verify("anything", null));
    }

    [Fact]
    public void JwtTokenService_CreatesTokenWithRoleAndOrganisationClaims()
    {
        var user = new UserAccount(
            "provider@ced.demo",
            "Demo Provider",
            UserRole.Provider);
        var organisation = new Organisation(
            "DEMO-UTILITY",
            "Simulated Energy Utility");
        var assignment = new OrganisationUserAssignment(
            user.Id,
            organisation.Id,
            UserRole.Provider);

        var service = new JwtTokenService(Options.Create(new JwtOptions
        {
            Issuer = "CED-Gate03",
            Audience = "CED-Gate03.Client",
            SigningKey = new string('s', 64),
            ExpiryMinutes = 60
        }));

        var result = service.CreateToken(user, assignment, organisation);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.Token);

        Assert.Equal("CED-Gate03", token.Issuer);
        Assert.Contains("CED-Gate03.Client", token.Audiences);
        Assert.Equal(UserRole.Provider.ToString(),
            token.Claims.Single(x => x.Type == ClaimTypes.Role).Value);
        Assert.Equal(organisation.Id.ToString(),
            token.Claims.Single(x => x.Type == "organisation_id").Value);
        Assert.Equal(organisation.Code,
            token.Claims.Single(x => x.Type == "organisation_code").Value);
        Assert.True(result.ExpiresAtUtc > DateTimeOffset.UtcNow);
    }
}
