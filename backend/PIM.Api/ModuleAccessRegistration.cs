using Prototype.Access;
using Microsoft.EntityFrameworkCore;

public static class ModuleAccessRegistration
{
 public static void AddModuleAccess(this WebApplicationBuilder builder)
 {
  var profile=System.Text.Json.JsonSerializer.Deserialize<AccessModule>("""{"id":"pim","title":"Thông tin sản phẩm","loginPath":"/api/pim/auth/login","loginField":"username","logoutPath":"/api/pim/auth/logout","csrfPath":"/api/pim/auth/csrf","demoPassword":"PimDemo!2026","demoUsers":["admin","editor","editor2","approver","steward","viewer"],"roles":["Viewer","CatalogEditor","CatalogApprover","Steward"],"screens":[{"id":"products","label":"Sản phẩm","href":"/?screen=products","apiPrefixes":["/api/pim/products","/api/pim/mappings","/api/pim/price-quote"]},{"id":"assets","label":"Tài nguyên","href":"/?screen=assets","apiPrefixes":["/api/pim/assets"]},{"id":"reference","label":"Dữ liệu tham chiếu","href":"/?screen=reference","apiPrefixes":["/api/pim/families","/api/pim/brands","/api/pim/owners"]},{"id":"operations","label":"Vận hành dữ liệu","href":"/?screen=operations","apiPrefixes":["/api/pim/imports","/api/pim/exports","/api/pim/exceptions","/api/pim/sources"]},{"id":"reports","label":"Báo cáo","href":"/?screen=reports","apiPrefixes":["/api/pim/reports"]},{"id":"audit","label":"Nhật ký","href":"/?screen=audit","apiPrefixes":["/api/pim/audit"]}],"roleScreens":{"Viewer":["products","assets"],"CatalogEditor":["products","assets","reference","operations"],"CatalogApprover":["products","assets","operations","reports","audit"],"Steward":["products","assets","reference","operations","reports","audit"]},"rolePermissions":{"Viewer":["pim.read"],"CatalogEditor":["pim.read","pim.products.write","pim.products.package.write"],"CatalogApprover":["pim.read","pim.products.approve","pim.products.cost.read","pim.products.price.write","pim.exports.run","pim.audit.read"],"Steward":["pim.read","pim.products.write","pim.products.cost.read","pim.audit.read"]}}""",new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
  builder.AddPrototypeAccess(profile,sp=>sp.GetRequiredService<PIM.Infrastructure.PimDbContext>().Database.GetConnectionString()!);
 }
}
