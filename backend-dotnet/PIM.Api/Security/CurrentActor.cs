using System.Security.Claims;
using PIM.Application;

namespace PIM.Api.Security;

public sealed class CurrentActor(IHttpContextAccessor accessor) : ICurrentActor
{
    ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    public string UserId => User.Identity?.Name ?? throw new UnauthorizedAccessException("AUTH_REQUIRED");
    public IReadOnlySet<string> Roles => User.FindAll(ClaimTypes.Role).Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
    public IReadOnlySet<string> LegalEntities => User.FindAll("legal_entity").Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
    public IReadOnlySet<string> Shops => User.FindAll("shop").Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
    public void RequireRole(params string[] roles) { if (!roles.Any(Roles.Contains)) throw new UnauthorizedAccessException("ROLE_DENIED"); }
    public void RequireLegalEntity(string legalEntityId) { if (!LegalEntities.Contains(legalEntityId)) throw new UnauthorizedAccessException("SCOPE_DENIED"); }
    public void RequireShop(string shopId) { if (!Shops.Contains(shopId)) throw new UnauthorizedAccessException("SCOPE_DENIED"); }
}
