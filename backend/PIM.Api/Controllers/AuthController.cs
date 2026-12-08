using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PIM.Application;

namespace PIM.Api.Controllers;

[ApiController, Route("api/pim/auth")]
public sealed class AuthController(IWebHostEnvironment environment, IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous, HttpPost("login"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("sign-in")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (!environment.IsDevelopment()) return NotFound();
        if (request.Password != "PimDemo!2026") return Unauthorized();
        var roles = request.Username.ToLowerInvariant() switch { "editor" => [PimRoles.CatalogEditor], "approver" => [PimRoles.CatalogApprover], "steward" => [PimRoles.Steward], "admin" => [PimRoles.Admin, PimRoles.CatalogEditor, PimRoles.CatalogApprover, PimRoles.Steward], _ => Array.Empty<string>() };
        if (roles.Length == 0) return Unauthorized();
        var claims = new List<Claim> { new(ClaimTypes.Name, request.Username.ToLowerInvariant()), new("legal_entity", "DEMO-ENTITY"), new("shop", "SHOP-DEMO") }; claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        HttpContext.User = principal;
        var csrf = antiforgery.GetAndStoreTokens(HttpContext).RequestToken!;
        Response.Cookies.Append("pim.csrf", csrf, new CookieOptions { SameSite = SameSiteMode.Strict, Secure = !environment.IsDevelopment() || Request.IsHttps, Path = "/" });
        return Ok(new { username = request.Username.ToLowerInvariant(), roles, csrfToken = csrf });
    }
    [HttpGet("me")] public IActionResult Me() => Ok(new { username = User.Identity?.Name, roles = User.FindAll(ClaimTypes.Role).Select(x => x.Value), legalEntities = User.FindAll("legal_entity").Select(x => x.Value), shops = User.FindAll("shop").Select(x => x.Value) });
    [HttpPost("logout")] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); Response.Cookies.Delete("pim.csrf"); return NoContent(); }
}
public sealed record LoginRequest(string Username, string Password);
