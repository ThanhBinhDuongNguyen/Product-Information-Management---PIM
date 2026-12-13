using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PIM.Application;
using PIM.Infrastructure;
namespace PIM.Api.Controllers;
[ApiController,Route("api/pim/products/{id:guid}/packaging")]
public sealed class PackagingController(PimDbContext db,PimService service,ICurrentActor actor):ControllerBase
{
 [HttpGet]public async Task<IActionResult> Get(Guid id,CancellationToken ct){var product=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(product is null)return NotFound();actor.RequireLegalEntity(product.LegalEntityId);var records=await db.PackagingMeasurements.AsNoTracking().Where(x=>x.ProductId==id).ToListAsync(ct);var sale=records.Where(x=>x.Context=="SalePack").MaxBy(x=>x.Version);return Ok(new{product.Id,product.Sku,product.Version,product.Status,verifiedSalePack=sale is not null&&sale.NetWeightKg==product.NetWeight&&sale.GrossWeightKg==product.GrossWeight&&sale.LengthCm==product.Length&&sale.WidthCm==product.Width&&sale.HeightCm==product.Height,records=records.OrderBy(x=>x.Context).ThenByDescending(x=>x.Version)});}
 [HttpPost]public Task<PIM.Domain.PackagingMeasurement> Record(Guid id,PackagingInput input,CancellationToken ct)=>service.RecordPackagingAsync(id,input,Request.Headers["Idempotency-Key"].ToString(),ct);
 [HttpGet("{recordId:guid}/handoff")]public async Task<IActionResult> Download(Guid id,Guid recordId,CancellationToken ct){var product=await db.Products.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id,ct);if(product is null)return NotFound();actor.RequireLegalEntity(product.LegalEntityId);actor.RequireRole(PimRoles.CatalogEditor,PimRoles.CatalogApprover,PimRoles.Steward,PimRoles.Admin);var measurement=await db.PackagingMeasurements.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==recordId&&x.ProductId==id,ct);return measurement is null?NotFound():File(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{schema="pim-packaging-local-v1",source="PIM",targets=new[]{"WMS","CHANNEL"},status="READY_FOR_HANDOFF",product.Id,product.Sku,measurement,automaticDelivery=false})),"application/json",$"packaging-{recordId}.json");}
}
