namespace PIM.Application;

public interface ICurrentActor
{
    string UserId { get; }
    IReadOnlySet<string> Roles { get; }
    IReadOnlySet<string> LegalEntities { get; }
    IReadOnlySet<string> Shops { get; }
    void RequireRole(params string[] roles);
    void RequireLegalEntity(string legalEntityId);
    void RequireShop(string shopId);
}

public static class PimRoles
{
    public const string CatalogEditor = "CatalogEditor";
    public const string CatalogApprover = "CatalogApprover";
    public const string Steward = "Steward";
    public const string Admin = "Admin";
}
