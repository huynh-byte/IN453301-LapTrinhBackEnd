using EduHub.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace EduHub.Api.Services;

public class TokenService(IConfiguration config, UserManager<ApplicationUser> users) : ITokenService
{
    // TODO(ch3b-T5): build and sign the access token.
    //   1. claims: ClaimTypes.NameIdentifier (user.Id), ClaimTypes.Email, ClaimTypes.Name, one ClaimTypes.Role per role
    //      (await users.GetRolesAsync(user)) and the user's own claims (await users.GetClaimsAsync(user)), e.g. Permission.
    //   2. key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:SecretKey"])); the secret is configuration, never code.
    //   3. expires = DateTime.UtcNow.AddMinutes(config.GetValue("Jwt:ExpiresMinutes", 30)): short-lived.
    //   4. SecurityTokenDescriptor { Subject, Issuer = config["Jwt:Issuer"], Audience = config["Jwt:Audience"], Expires,
    //      SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256) }, then
    //      new JsonWebTokenHandler().CreateToken(descriptor) (namespace Microsoft.IdentityModel.JsonWebTokens).
    //   Return new TokenResult(token, expires).
    public Task<TokenResult> CreateAccessTokenAsync(ApplicationUser user)
    {
        _ = (config, users);   // remove this line when you implement the method
        throw new NotImplementedException("TODO(ch3b-T5)");
    }
}
