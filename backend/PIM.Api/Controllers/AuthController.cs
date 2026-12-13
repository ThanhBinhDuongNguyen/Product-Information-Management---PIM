using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PIM.Application;
using PIM.Api.Security;

namespace PIM.Api.Controllers;

[ApiController, Route("api/pim/auth")]
public sealed class AuthController(IWebHostEnvironment environment, IAntiforgery antiforgery, OperatorAccounts accounts) : ControllerBase
{
    private sealed record DemoUser(string Username, string DisplayName, string[] Roles, string[] Permissions, string Note);

    private static readonly DemoUser[] DemoUsers =
    [
        new("admin", "Quản trị PIM", [PimRoles.Admin, PimRoles.CatalogEditor, PimRoles.CatalogApprover, PimRoles.Steward],
            ["pim.read", "pim.products.write", "pim.products.price.write", "pim.products.package.write", "pim.products.cost.read", "pim.products.approve", "pim.products.archive", "pim.exports.run", "pim.audit.read"],
            "Toàn quyền catalog, giá vốn, phê duyệt & xuất kênh"),
        new("editor", "Biên tập catalog 1", [PimRoles.CatalogEditor],
            ["pim.read", "pim.products.write", "pim.products.package.write"],
            "Biên tập sản phẩm & đóng gói; che giá vốn (ID riêng)"),
        new("editor2", "Biên tập catalog 2", [PimRoles.CatalogEditor],
            ["pim.read", "pim.products.write", "pim.products.package.write"],
            "Cùng vai trò CatalogEditor, ID & audit tách biệt"),
        new("approver", "Người duyệt & giá", [PimRoles.CatalogApprover],
            ["pim.read", "pim.products.approve", "pim.products.cost.read", "pim.products.price.write", "pim.exports.run", "pim.audit.read"],
            "Duyệt sản phẩm, sửa giá vốn/bán, xuất kênh"),
        new("steward", "Quản lý chất lượng dữ liệu", [PimRoles.Steward],
            ["pim.read", "pim.products.write", "pim.products.cost.read", "pim.audit.read"],
            "Rà soát ngoại lệ, xem giá vốn & lịch sử"),
        new("viewer", "Chỉ xem", ["Viewer"],
            ["pim.read"],
            "Chỉ xem danh mục (che giá vốn, không ghi/xuất)"),
    ];

    [AllowAnonymous, HttpGet("demo-accounts")]
    public IActionResult DemoAccounts()
    {
        if (!environment.IsDevelopment()) return Ok(Array.Empty<object>());
        return Ok(DemoUsers.Select(u => new { username = u.Username, displayName = u.DisplayName, roles = u.Roles, permissions = u.Permissions, note = u.Note }));
    }

    [AllowAnonymous, HttpGet("settings")]
    public IActionResult Settings() => Ok(new { demoLogin = environment.IsDevelopment() });

    [AllowAnonymous, HttpGet("csrf")]
    public IActionResult Csrf() => Ok(new { csrfToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous, HttpPost("login"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("sign-in")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var principal = accounts.Authenticate(request.Username, request.Password);
        if (principal is null && environment.IsDevelopment() && request.Password == "PimDemo!2026")
        {
            var found = DemoUsers.FirstOrDefault(u=>string.Equals(u.Username,request.Username?.Trim(),StringComparison.OrdinalIgnoreCase));
            if(found is null)return Unauthorized();
            var claims=new List<Claim>{new(ClaimTypes.Name,found.Username),new(ClaimTypes.NameIdentifier,found.Username),new("nexus_display_name",found.DisplayName),new("legal_entity","DEMO-ENTITY"),new("shop","SHOP-DEMO")};
            claims.AddRange(found.Roles.Select(role=>new Claim(ClaimTypes.Role,role)));
            claims.AddRange(found.Permissions.Select(p=>new Claim("pim_permission",p)));
            principal=new ClaimsPrincipal(new ClaimsIdentity(claims,CookieAuthenticationDefaults.AuthenticationScheme));
        }
        if (principal is null) return Unauthorized();
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        HttpContext.User = principal;
        var csrf = antiforgery.GetAndStoreTokens(HttpContext).RequestToken!;
        Response.Cookies.Append("pim.csrf", csrf, new CookieOptions { SameSite = SameSiteMode.Strict, Secure = !environment.IsDevelopment() || Request.IsHttps, Path = "/" });
        return Ok(new { username = principal.Identity!.Name, roles = principal.FindAll(ClaimTypes.Role).Select(role => role.Value), csrfToken = csrf });
    }

    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        username = User.Identity?.Name,
        displayName = User.FindFirstValue("nexus_display_name") ?? User.Identity?.Name,
        roles = User.FindAll(ClaimTypes.Role).Select(x => x.Value),
        permissions = User.FindAll("pim_permission").Select(x => x.Value),
        legalEntities = User.FindAll("legal_entity").Select(x => x.Value),
        shops = User.FindAll("shop").Select(x => x.Value)
    });

    [HttpPost("logout")] public async Task<IActionResult> Logout() { await HttpContext.SignOutAsync(); Response.Cookies.Delete("pim.csrf"); return NoContent(); }
}
public sealed record LoginRequest(string Username, string Password);
