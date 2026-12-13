using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PIM.Application;
using PIM.Domain;
using PIM.Infrastructure;
using Xunit;
namespace PIM.Tests;
public sealed class AtomicCommandTests
{
 [Fact]public async Task FailedCommandReceiptRollsBackPreviouslySavedProductAndAuditThenRetrySucceeds(){await using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();var fault=new ReceiptFailure();var options=new DbContextOptionsBuilder<PimDbContext>().UseSqlite(connection).AddInterceptors(fault).Options;await using(var seed=new PimDbContext(options)){await seed.Database.MigrateAsync();}
 var command=new ProductInput("LE","ATOMIC-SKU","Atomic","Family","EA","Brand",null,null,null,null,null,null,null,null,null,null,null,null,null,null,null);
 await using(var db=new PimDbContext(options)){var service=new PimService(db,new Actor());await Assert.ThrowsAsync<InvalidOperationException>(()=>service.CreateProductAsync(command,"ATOMIC-KEY",default));}
 await using(var db=new PimDbContext(options)){Assert.Empty(await db.Products.ToListAsync());Assert.Empty(await db.ProductVersions.ToListAsync());Assert.Empty(await db.AuditLogs.ToListAsync());Assert.Empty(await db.IdempotencyRecords.ToListAsync());var service=new PimService(db,new Actor());var result=await service.CreateProductAsync(command,"ATOMIC-KEY",default);var replay=await service.CreateProductAsync(command,"ATOMIC-KEY",default);Assert.Equal(result.Id,replay.Id);Assert.Single(await db.Products.ToListAsync());Assert.Single(await db.IdempotencyRecords.ToListAsync());}}
 sealed class ReceiptFailure:SaveChangesInterceptor{bool fail=true;public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken ct=default){if(fail&&data.Context!.ChangeTracker.Entries<IdempotencyRecord>().Any(x=>x.State==EntityState.Added)){fail=false;throw new InvalidOperationException("Injected failure after business rows were saved, before command receipt persisted");}return ValueTask.FromResult(result);}}
 sealed class Actor:ICurrentActor{public string UserId=>"maker";public IReadOnlySet<string> Roles=>new HashSet<string>{PimRoles.CatalogEditor};public IReadOnlySet<string> LegalEntities=>new HashSet<string>{"LE"};public IReadOnlySet<string> Shops=>new HashSet<string>{"SHOP-DEMO"};public void RequireRole(params string[] roles){if(!roles.Any(Roles.Contains))throw new UnauthorizedAccessException();}public void RequireLegalEntity(string legal){if(!LegalEntities.Contains(legal))throw new UnauthorizedAccessException();}public void RequireShop(string shop){if(!Shops.Contains(shop))throw new UnauthorizedAccessException();}}
}
