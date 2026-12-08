using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(UserManager<ApplicationUser> users, ITokenService tokens) : ControllerBase
{
    // TODO(ch3b-T5): register.
    //   - email = request.Email.Trim().ToLowerInvariant(); if users.FindByEmailAsync(email) finds one -> 409 Problem Details.
    //   - create ApplicationUser { UserName = email, Email = email, FirstName, LastName } with users.CreateAsync(user, request.Password)
    //     (Identity hashes the password). If it fails (weak password...) add each error to ModelState under the field
    //     "Password" and return ValidationProblem(ModelState) -> 400 problem+json.
    //   - users.AddToRoleAsync(user, IdentitySeeder.MemberRole); return 201 with a UserDto (Created("/api/auth/me", dto)).
    [HttpPost("register")]
    public Task<IActionResult> Register(RegisterRequest request)
    {
        _ = (users, tokens);   // remove this line when you implement the actions
        throw new NotImplementedException("TODO(ch3b-T5)");
    }

    // TODO(ch3b-T5): login. FindByEmailAsync + CheckPasswordAsync. Wrong email and wrong password must give the SAME 401
    //   Problem Details (do not reveal which emails exist). On success: tokens.CreateAccessTokenAsync(user) and
    //   Ok(new TokenResponse(token.Token, token.ExpiresAt)).
    [HttpPost("login")]
    public Task<IActionResult> Login(LoginRequest request) => throw new NotImplementedException("TODO(ch3b-T5)");

    // TODO(ch3b-T5): [Authorize] this action, then return Ok(new MeDto(userId, email, roles, isAdmin)) read from the validated
    //   token (User.FindFirstValue(ClaimTypes.NameIdentifier), User.FindAll(ClaimTypes.Role), User.IsInRole("Admin")).
    [HttpGet("me")]
    public IActionResult Me() => throw new NotImplementedException("TODO(ch3b-T5)");
}
