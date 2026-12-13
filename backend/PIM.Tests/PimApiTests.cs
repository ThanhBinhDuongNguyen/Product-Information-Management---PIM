using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PIM.Infrastructure;
using Xunit;

namespace PIM.Tests;

public sealed class PimFactory : WebApplicationFactory<Program>
{
    readonly string database = Path.Combine(Path.GetTempPath(), "pim-tests-" + Guid.NewGuid() + ".db");
    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development").ConfigureServices(services =>
    {
        services.RemoveAll<DbContextOptions<PimDbContext>>(); services.RemoveAll<PimDbContext>();
        services.AddDbContext<PimDbContext>(options => options.UseSqlite($"Data Source={database}"));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
    });
}

public sealed class PimApiTests
{
    static HttpClient Client(PimFactory factory) => factory.CreateClient(new() { AllowAutoRedirect = false });
    static async Task Login(HttpClient client, string user)
    {
        var response = await client.PostAsJsonAsync("/api/pim/auth/login", new { username = user, password = "PimDemo!2026" }); response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(); client.DefaultRequestHeaders.Remove("X-CSRF-Token"); client.DefaultRequestHeaders.Add("X-CSRF-Token", body.GetProperty("csrfToken").GetString());
    }
    static async Task<HttpResponseMessage> Post(HttpClient client, string path, object body, string key) { client.DefaultRequestHeaders.Remove("Idempotency-Key"); client.DefaultRequestHeaders.Add("Idempotency-Key", key); return await client.PostAsJsonAsync(path, body); }
    static async Task AssertSuccess(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"Expected success but received {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
    static async Task UploadMain(HttpClient client, string id, string code) {
         var families=await client.GetFromJsonAsync<JsonElement>("/api/pim/families?legalEntityId=DEMO-ENTITY");
         if(!families.EnumerateArray().Any(x=>x.GetProperty("code").GetString()=="Footwear"))await AssertSuccess(await client.PutAsJsonAsync("/api/pim/families/Footwear",new{legalEntityId="DEMO-ENTITY",label="Declared test schema",expectedVersion=0,attributes=Array.Empty<object>()}));
         using var form = new MultipartFormDataContent();
         form.Add(new StringContent("DEMO-ENTITY"), "legalEntityId"); form.Add(new StringContent(id), "productId");
         form.Add(new StringContent(code), "code"); form.Add(new StringContent("Main image"), "label"); form.Add(new StringContent("true"), "isMain");
        form.Add(new ByteArrayContent(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==")), "file", "test.png");
         await AssertSuccess(await client.PostAsync("/api/pim/assets/upload", form));
     }
    static object Product(string sku, bool priced = false) => new { legalEntityId = "DEMO-ENTITY", sku, name = "Test Product",packagingSourceReference="DEMO measured fixture, kg/cm, sale pack",packagingMeasuredAt=new DateTimeOffset(2026,11,27,0,0,0,TimeSpan.Zero), family = "Footwear", uom = "EA", brandCode = "test", gtin = TestGtin(sku), netWeight = .2m, grossWeight = .3m, length = 10m, width = 5m, height = 3m, countryOfOrigin = "Vietnam", returnPolicy = "30-day return", contactEmail = "support@test.local", currency = priced ? "VND" : null, costMinor = priced ? (long?)10000L : null, salePriceMinor = priced ? (long?)20000L : null, sellerFeeRate = priced ? (decimal?).1m : null, voucherFundingMinor = priced ? (long?)0L : null, minimumMarginRate = priced ? (decimal?)0m : null, otherCostsMinor = priced ? (long?)0L : null };

    static string TestGtin(string sku) {
        var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sku.Trim().ToUpperInvariant()));
        var digits = string.Concat(hash.Take(12).Select(x => (char)('0' + x % 10)));
        var sum = digits.Reverse().Select((x, i) => (x - '0') * (i % 2 == 0 ? 3 : 1)).Sum();
        return digits + ((10 - sum % 10) % 10);
    }

    [Fact]
    public async Task Barcode_conflicts_are_rejected_on_create_and_update()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "admin");
        var first = await Post(client, "/api/pim/products", Product("BARCODE-A"), "barcode-a"); await AssertSuccess(first);
        var duplicate = JsonSerializer.SerializeToNode(Product("BARCODE-B"))!; duplicate["gtin"] = TestGtin("BARCODE-A");
        Assert.Equal(HttpStatusCode.Conflict, (await Post(client, "/api/pim/products", duplicate, "barcode-duplicate")).StatusCode);
        var second = await Post(client, "/api/pim/products", Product("BARCODE-B"), "barcode-b"); await AssertSuccess(second);
        var product = System.Text.Json.Nodes.JsonNode.Parse(await second.Content.ReadAsStringAsync())!;
        var id = product["id"]!.GetValue<string>(); product["gtin"] = TestGtin("BARCODE-A");
        Assert.Equal(HttpStatusCode.Conflict, (await client.PatchAsJsonAsync("/api/pim/products/" + id, new { product, expectedVersion = 1, reason = "Duplicate barcode" })).StatusCode);
        var unchanged = await client.GetFromJsonAsync<JsonElement>("/api/pim/products/" + id);
        Assert.Equal(TestGtin("BARCODE-B"), unchanged.GetProperty("gtin").GetString());
    }

    [Fact]
    public async Task Backdated_mapping_cannot_overlap_a_future_mapping()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "editor");
        var products = await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY");
        var productId = products[0].GetProperty("id").GetString();
        object Mapping(DateTimeOffset date) => new { legalEntityId = "DEMO-ENTITY", shopId = "SHOP-DEMO", productId, channel = "TIKTOK", listingId = "OVERLAP", variantId = "ONE", effectiveAt = date, uom = "EA" };
        var future = DateTimeOffset.UtcNow.AddDays(2);
        await AssertSuccess(await Post(client, "/api/pim/mappings", Mapping(future), "future-mapping"));
        Assert.Equal(HttpStatusCode.Conflict, (await Post(client, "/api/pim/mappings", Mapping(future.AddDays(-1)), "backdated-mapping")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post(client, "/api/pim/mappings", Mapping(future.AddDays(1)), "later-mapping")).StatusCode);
        var maps = await client.GetFromJsonAsync<JsonElement>("/api/pim/mappings?legalEntityId=DEMO-ENTITY&shopId=SHOP-DEMO");
        Assert.Single(maps.EnumerateArray(), x => x.GetProperty("listingId").GetString() == "OVERLAP");
    }

    [Theory]
    [InlineData("iVBORw0KGgo=")]
    [InlineData("/9j/")]
    [InlineData("UklGRgAAAABXRUJQ")]
    public async Task Broken_image_uploads_are_rejected(string payload)
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "editor");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("DEMO-ENTITY"), "legalEntityId"); form.Add(new StringContent("broken-image"), "code");
        form.Add(new StringContent("Broken"), "label"); form.Add(new ByteArrayContent(Convert.FromBase64String(payload)), "file", "broken.png");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/pim/assets/upload", form)).StatusCode);
    }

    [Fact]
    public async Task Existing_broken_main_image_cannot_pass_review()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "admin");
        var response = await Post(client, "/api/pim/products", Product("BROKEN-LEGACY", true), "legacy-image-product"); await AssertSuccess(response);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using (var scope = factory.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<PimDbContext>();
            db.MediaAssets.Add(new PIM.Domain.MediaAsset { Id = Guid.NewGuid(), LegalEntityId = "DEMO-ENTITY", ProductId = id, Code = "broken-legacy-main", Label = "Broken", IsMain = true, MimeType = "image/png", Content = Convert.FromBase64String("iVBORw0KGgo="), SizeBytes = 8 });
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post(client, $"/api/pim/products/{id}/submit-review", new { expectedVersion = 1 }, "broken-review")).StatusCode);
    }

    [Fact]
    public async Task Authentication_scope_and_idempotency_are_enforced()
    {
        await using var factory = new PimFactory(); using var client = Client(factory);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/pim/products?legalEntityId=DEMO-ENTITY")).StatusCode);
        await Login(client, "editor");
        var first = await Post(client, "/api/pim/products", Product("  sku-a  "), "create-a"); Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstId = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var replay = await Post(client, "/api/pim/products", Product("sku-a"), "create-a"); await AssertSuccess(replay); Assert.Equal(firstId, (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Post(client, "/api/pim/products", Product("sku-b"), "create-a")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/pim/products?legalEntityId=OTHER-ENTITY")).StatusCode);
    }

    [Fact]
    public async Task Review_requires_independent_approver_and_valid_gate()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "editor");
        await Login(client, "admin");
         var created = await Post(client, "/api/pim/products", Product("REVIEW-1", true), "review-product"); await AssertSuccess(created);
         var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
         await UploadMain(client, id!, "review-main");
         await Login(client, "editor"); var product = await client.GetFromJsonAsync<JsonElement>("/api/pim/products/" + id);
        await AssertSuccess(await Post(client, $"/api/pim/products/{id}/submit-review", new { expectedVersion = product.GetProperty("version").GetInt32() }, "submit-seed"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, $"/api/pim/products/{id}/approve", new { expectedVersion = 3, acceptedWarnings = Array.Empty<string>() }, "self-approve")).StatusCode);
        await Login(client, "admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, $"/api/pim/products/{id}/approve", new { expectedVersion = 3 }, "maker-admin-approve")).StatusCode);
        await Login(client, "approver");
        await AssertSuccess(await Post(client, $"/api/pim/products/{id}/approve", new { expectedVersion = 3, acceptedWarnings = Array.Empty<string>() }, "approve-seed"));
    }

    [Fact]
    public async Task Import_preview_does_not_create_product_and_commit_is_idempotent()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "editor");
        var before = (await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY")).GetArrayLength();
        var preview = await Post(client, "/api/pim/imports/preview", new { legalEntityId = "DEMO-ENTITY", shopId = "SHOP-DEMO", fileName = "test.csv", lines = new[] { new { lineNumber = 2, sku = "IM-1", name = "Imported", family = "Footwear", expectedVersion = (int?)null, rawJson = "{\"lineNumber\":2,\"sku\":\"IM-1\",\"name\":\"Imported\",\"family\":\"Footwear\"}" } } }, "preview-1");
        preview.EnsureSuccessStatusCode(); Assert.Equal(before, (await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY")).GetArrayLength());
        var id = (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await AssertSuccess(await Post(client, $"/api/pim/imports/{id}/commit", new { }, "commit-1"));
        Assert.Equal(before + 1, (await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY")).GetArrayLength());
        await AssertSuccess(await Post(client, $"/api/pim/imports/{id}/commit", new { }, "commit-1"));
        Assert.Equal(before + 1, (await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY")).GetArrayLength());
    }

    [Fact]
    public async Task Quote_separates_seller_and_platform_funding_and_requires_assumptions()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client,"editor");
        var missing = await Post(client,"/api/pim/price-quote",new { vouchers=Array.Empty<object>() },"quote-missing");
        Assert.Equal("missingData",(await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var result = await Post(client,"/api/pim/price-quote",new { currency="VND",salePriceMinor=20000,costMinor=10000,sellerFeeRate=.1m,otherCostsMinor=0,minimumMarginRate=.1m,vouchers=new[]{new{amountMinor=2000,funding="seller"},new{amountMinor=1000,funding="seller"},new{amountMinor=1000,funding="platform"}} },"quote-funded");
        await AssertSuccess(result); var body=await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("17000",body.GetProperty("netRevenueMinor").GetString()); Assert.Equal("5300",body.GetProperty("contributionMinor").GetString()); Assert.Equal("passed",body.GetProperty("status").GetString());
        var blocked=await Post(client,"/api/pim/price-quote",new { currency="VND",salePriceMinor=20000,costMinor=10000,sellerFeeRate=.1m,otherCostsMinor=0,minimumMarginRate=0m,vouchers=new[]{new{amountMinor=10000,funding="seller"}} },"quote-blocked");
        Assert.Equal("blocked",(await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Field_permissions_and_stale_versions_are_checked_at_API()
    {
        await using var factory = new PimFactory(); using var client=Client(factory); await Login(client,"editor");
        var created=await Post(client,"/api/pim/products",Product("RBAC-1"),"rbac-create");await AssertSuccess(created);
        var row=System.Text.Json.Nodes.JsonNode.Parse(await created.Content.ReadAsStringAsync())!;var id=row["id"]!.GetValue<string>();
        row["salePriceMinor"]=50000; var denied=await client.PatchAsJsonAsync("/api/pim/products/"+id,new{product=row,expectedVersion=1,reason="Attempt price edit"});
        Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Login(client,"admin");
        var ok=await client.PatchAsJsonAsync("/api/pim/products/"+id,new{product=row,expectedVersion=1,reason="Authorized price"});
        await AssertSuccess(ok);
        var conflict=await client.PatchAsJsonAsync("/api/pim/products/"+id,new{product=row,expectedVersion=1,reason="Stale form"});
        Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode);
    }

    [Fact]
    public async Task Asset_upload_persists_bytes_and_revocation_invalidates_content()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"editor");
        var created=await Post(client,"/api/pim/products",Product("MEDIA-1"),"media-product");await AssertSuccess(created);var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        var bytes=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg==");
        using var form=new MultipartFormDataContent();form.Add(new StringContent("DEMO-ENTITY"),"legalEntityId");form.Add(new StringContent(id),"productId");form.Add(new StringContent("media-test"),"code");form.Add(new StringContent("Test image"),"label");form.Add(new StringContent("true"),"isMain");form.Add(new ByteArrayContent(bytes),"file","test.png");
        var uploaded=await client.PostAsync("/api/pim/assets/upload",form);await AssertSuccess(uploaded);var asset=await uploaded.Content.ReadFromJsonAsync<JsonElement>();var assetId=asset.GetProperty("id").GetString();
        Assert.Equal(bytes,await client.GetByteArrayAsync("/api/pim/assets/"+assetId+"/content"));
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(client,"/api/pim/assets/"+assetId+"/revoke-rights",new{},"editor-revoke")).StatusCode);
        await Login(client,"approver");await AssertSuccess(await Post(client,"/api/pim/assets/"+assetId+"/revoke-rights",new{},"approver-revoke"));
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/api/pim/assets/"+assetId+"/content")).StatusCode);
        var product=await client.GetFromJsonAsync<JsonElement>("/api/pim/products/"+id);Assert.Equal(3,product.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task Family_rules_persist_and_cannot_change_type_when_in_use()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"editor");
        var schema=new{legalEntityId="DEMO-ENTITY",label="Test schema",expectedVersion=0,attributes=new[]{new{code="memory",label="Memory",type="number",required=true,unit="GB"}}};
        await AssertSuccess(await client.PutAsJsonAsync("/api/pim/families/TEST-FAMILY",schema));
        var row=System.Text.Json.JsonSerializer.SerializeToNode(Product("SCHEMA-1"))!;row["family"]="TEST-FAMILY";row["attributes"]=new System.Text.Json.Nodes.JsonObject{["memory"]="sixteen"};
        Assert.Equal(HttpStatusCode.BadRequest,(await Post(client,"/api/pim/products",row,"schema-invalid")).StatusCode);
        row["attributes"]!["memory"]="16";await AssertSuccess(await Post(client,"/api/pim/products",row,"schema-valid"));
        var changed=new{legalEntityId="DEMO-ENTITY",label="Test schema",expectedVersion=1,attributes=new[]{new{code="memory",label="Memory",type="text",required=true,unit="GB"}}};
        Assert.Equal(HttpStatusCode.Conflict,(await client.PutAsJsonAsync("/api/pim/families/TEST-FAMILY",changed)).StatusCode);
    }

    [Fact]
    public async Task Case_requires_verified_outcome_and_uses_actual_version()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"editor");
        var created=await Post(client,"/api/pim/exceptions",new{legalEntityId="DEMO-ENTITY",ownerRole="CatalogEditor",owner="binh",action="Investigate",reasonCode="Missing source",evidence="ticket-1"},"case-create");await AssertSuccess(created);var id=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await AssertSuccess(await Post(client,$"/api/pim/exceptions/{id}/transition",new{status="waitingExternal",expectedVersion=1,evidence="ticket-2"},"case-wait"));
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(client,$"/api/pim/exceptions/{id}/transition",new{status="closed",expectedVersion=2,evidence="ticket-2",verifiedOutcome="Fixed"},"case-editor-close")).StatusCode);
        await Login(client,"approver");
        Assert.Equal(HttpStatusCode.UnprocessableEntity,(await Post(client,$"/api/pim/exceptions/{id}/transition",new{status="closed",expectedVersion=2,evidence="ticket-2"},"case-no-proof")).StatusCode);
        var closed=await Post(client,$"/api/pim/exceptions/{id}/transition",new{status="closed",expectedVersion=2,evidence="source-response",verifiedOutcome="Rechecked source and fixed data"},"case-close");await AssertSuccess(closed);
        Assert.Equal("source-response",(await closed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("evidence").GetString());
    }

    [Fact]
    public async Task Source_freeze_blocks_writer_and_requires_independent_checker()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"admin");
        await AssertSuccess(await Post(client,"/api/pim/sources/switch",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",targetMode="connected",expectedVersion=1,checkpoint="reconcile-record-123"},"source-propose"));
        Assert.Equal(HttpStatusCode.Conflict,(await Post(client,"/api/pim/products",Product("FROZEN"),"frozen-write")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await Post(client,"/api/pim/sources/confirm",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",expectedVersion=2},"source-self")).StatusCode);
        await Login(client,"approver");await AssertSuccess(await Post(client,"/api/pim/sources/confirm",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",expectedVersion=2},"source-checker"));
    }

    [Fact]
    public async Task Mapping_replacement_is_atomic_and_keeps_old_record()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"editor");
        var maps=await client.GetFromJsonAsync<JsonElement>("/api/pim/mappings?legalEntityId=DEMO-ENTITY&shopId=SHOP-DEMO");var old=maps[0];
        var created=await Post(client,"/api/pim/products",Product("MAP-NEW"),"mapping-new");await AssertSuccess(created);var productId=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        var replaced=await Post(client,"/api/pim/mappings/"+old.GetProperty("id").GetString()+"/replace",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",productId,channel=old.GetProperty("channel").GetString(),listingId=old.GetProperty("listingId").GetString(),variantId=old.GetProperty("variantId").GetString(),expectedVersion=old.GetProperty("version").GetInt32()},"replace-map");await AssertSuccess(replaced);
        maps=await client.GetFromJsonAsync<JsonElement>("/api/pim/mappings?legalEntityId=DEMO-ENTITY&shopId=SHOP-DEMO");
        Assert.Equal(2,maps.GetArrayLength());Assert.Single(maps.EnumerateArray(), x=>x.GetProperty("status").GetString()=="active");
        Assert.Equal("superseded",maps.EnumerateArray().Single(x=>x.GetProperty("id").GetString()==old.GetProperty("id").GetString()).GetProperty("status").GetString());
    }


    [Fact]
    public async Task Export_keeps_full_csv_snapshot_after_product_changes()
    {
        await using var factory=new PimFactory();using var client=Client(factory);await Login(client,"admin");
        var created=await Post(client,"/api/pim/products",Product("EXPORT-SNAPSHOT",true),"export-product");await AssertSuccess(created);var product=await created.Content.ReadFromJsonAsync<JsonElement>();var id=product.GetProperty("id").GetString();
        await UploadMain(client,id!,"snapshot-main");
        var mapping=await Post(client,"/api/pim/mappings",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",productId=id,channel="TIKTOK",listingId="LIST-SNAPSHOT",variantId="VAR-SNAPSHOT",effectiveAt=DateTimeOffset.UtcNow,uom="EA"},"snapshot-mapping");await AssertSuccess(mapping);var mappingId=(await mapping.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await Login(client,"editor");await AssertSuccess(await Post(client,$"/api/pim/products/{id}/submit-review",new{expectedVersion=2},"snapshot-review"));
        await Login(client,"approver");await AssertSuccess(await Post(client,$"/api/pim/products/{id}/approve",new{expectedVersion=3},"snapshot-approve"));
        var export=await Post(client,"/api/pim/exports",new{legalEntityId="DEMO-ENTITY",shopId="SHOP-DEMO",productId=id,mappingId,expectedProductVersion=4},"snapshot-export");await AssertSuccess(export);
        var exported=await export.Content.ReadFromJsonAsync<JsonElement>();var exportId=exported.GetProperty("id").GetString();var csv=exported.GetProperty("csvContent").GetString();
        Assert.Contains("attributesJson,mediaJson,packagingJson,familySchemaVersion,familyRulesJson",csv);Assert.Contains("snapshot-main",csv);
        product=await client.GetFromJsonAsync<JsonElement>("/api/pim/products/"+id);var edited=System.Text.Json.Nodes.JsonNode.Parse(product.GetRawText())!;edited["name"]="NEW NAME";
        await Login(client,"admin");await AssertSuccess(await client.PatchAsJsonAsync("/api/pim/products/"+id,new{product=edited,expectedVersion=5,reason="Changed after export"}));
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(csv!),await client.GetByteArrayAsync($"/api/pim/exports/{exportId}/csv"));
    }

    [Fact]
    public async Task Additive_migrations_preserve_old_catalog_and_create_backup()
    {
        var folder=Path.Combine(Path.GetTempPath(),"pim-migration-"+Guid.NewGuid());Directory.CreateDirectory(folder);var path=Path.Combine(folder,"existing.db");
        var collection=new ServiceCollection();collection.AddDbContext<PimDbContext>(options=>options.UseSqlite("Data Source="+path));
        await using var provider=collection.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PimDbContext>();
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db).MigrateAsync("20261127141531_InitialPim");
        var id=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO Products (Id,LegalEntityId,Sku,NormalizedSku,Name,Family,Uom,BrandCode,Status,Version,DimensionUnit,CreatedAt,UpdatedAt,LegacyPriceRaw,CostMinor) VALUES ({id},'DEMO-ENTITY','OLD-SKU','OLDSKU','Original name','Old family','EA','old-brand','Draft',7,'CM',{now},{now},'unknown currency legacy',123456)");
        await DevelopmentSeed.InitializeAsync(scope.ServiceProvider);
        var product=await db.Products.SingleAsync(x=>x.Id==id);
        Assert.Equal("Original name",product.Name);Assert.Equal(7,product.Version);Assert.Equal(123456,product.CostMinor);Assert.Null(product.Currency);Assert.Null(product.MinimumMarginRate);Assert.Equal("unknown currency legacy",product.LegacyPriceRaw);
        Assert.Equal("{}", product.AttributesJson);
        Assert.Empty(CatalogSchema.ReadAttributes(product.AttributesJson));
        Assert.Single(Directory.GetFiles(Path.Combine(folder,".backups"),"*.db"));
    }


    [Theory]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public async Task Legacy_empty_attributes_do_not_break_list_detail_or_schema_validation(string json)
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "editor");
        Guid productId;
        using (var scope = factory.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<PimDbContext>();
            var product = await db.Products.FirstAsync(); productId = product.Id;
            product.AttributesJson = json;
            db.CatalogFamilies.Add(new PIM.Domain.CatalogFamily { Id = Guid.NewGuid(), LegalEntityId = product.LegalEntityId, Code = product.Family, Label = product.Family, RulesJson = "[]" });
            await db.SaveChangesAsync();
            await CatalogSchema.ValidateAsync(db, product, true, default);
        }
        var list = await client.GetAsync("/api/pim/products?legalEntityId=DEMO-ENTITY"); await AssertSuccess(list);
        var detail = await client.GetFromJsonAsync<JsonElement>("/api/pim/products/" + productId);
        Assert.Equal(JsonValueKind.Object, detail.GetProperty("attributes").ValueKind);
        Assert.Empty(detail.GetProperty("attributes").EnumerateObject());
    }


    [Fact]
    public async Task Repair_migration_fixes_existing_blanks_and_preserves_valid_attributes()
    {
        var folder=Path.Combine(Path.GetTempPath(),"pim-json-repair-"+Guid.NewGuid());Directory.CreateDirectory(folder);
        var services=new ServiceCollection();services.AddDbContext<PimDbContext>(options=>options.UseSqlite("Data Source="+Path.Combine(folder,"existing.db")));
        await using var provider=services.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PimDbContext>();
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db).MigrateAsync("20261209073431_ExportEvidence");
        var blank=new PIM.Domain.Product{Id=Guid.NewGuid(),LegalEntityId="DEMO-ENTITY",Sku="LEGACY-BLANK",NormalizedSku="LEGACYBLANK",Name="Original",Family="legacy",AttributesJson=" \t\r\n",Version=7,CostMinor=123456};
        var valid=new PIM.Domain.Product{Id=Guid.NewGuid(),LegalEntityId="DEMO-ENTITY",Sku="LEGACY-VALID",NormalizedSku="LEGACYVALID",Name="Keep attributes",Family="legacy",AttributesJson="{\"memory\":\"16\"}"};
        db.Products.AddRange(blank,valid);await db.SaveChangesAsync();db.ChangeTracker.Clear();
        await DevelopmentSeed.InitializeAsync(scope.ServiceProvider);
        var repaired=await db.Products.SingleAsync(x=>x.Id==blank.Id);
        Assert.Equal("{}",repaired.AttributesJson);Assert.Equal(7,repaired.Version);Assert.Equal(123456,repaired.CostMinor);Assert.Equal("Original",repaired.Name);
        Assert.Equal("{\"memory\":\"16\"}",(await db.Products.SingleAsync(x=>x.Id==valid.Id)).AttributesJson);
        Assert.Single(Directory.GetFiles(Path.Combine(folder,".backups"),"*.db"));
    }

    [Fact]
    public async Task Int64_money_roundtrips_create_edit_redaction_and_quote_without_precision_loss()
    {
        await using var factory = new PimFactory(); using var client = Client(factory); await Login(client, "admin");
        var input = JsonSerializer.SerializeToNode(Product("INT64-FULL", true))!;
        input["costMinor"] = "9007199254740993"; input["salePriceMinor"] = "9223372036854775807";
        var created = await Post(client, "/api/pim/products", input, "int64-create"); await AssertSuccess(created);
        var body = JsonSerializer.Deserialize<JsonElement>(await created.Content.ReadAsStringAsync()); var id = body.GetProperty("id").GetString();
        Assert.Equal("9007199254740993", body.GetProperty("costMinor").GetString()); Assert.Equal("9223372036854775807", body.GetProperty("salePriceMinor").GetString());
        await Login(client, "editor");
        var visible = await client.GetFromJsonAsync<JsonElement>("/api/pim/products/" + id);
        Assert.Equal(JsonValueKind.Null, visible.GetProperty("costMinor").ValueKind);
        Assert.Equal("9223372036854775807", visible.GetProperty("salePriceMinor").GetString());
        var edited = System.Text.Json.Nodes.JsonNode.Parse(visible.GetRawText())!; edited["name"] = "Exact price retained";
        await AssertSuccess(await client.PatchAsJsonAsync("/api/pim/products/" + id, new { product = edited, expectedVersion = 1, reason = "Metadata edit preserves masked money" }));
        await Login(client, "admin");
        var current = await client.GetFromJsonAsync<JsonElement>("/api/pim/products/" + id);
        Assert.Equal("9007199254740993", current.GetProperty("costMinor").GetString()); Assert.Equal("9223372036854775807", current.GetProperty("salePriceMinor").GetString());
        var quote = await Post(client, "/api/pim/price-quote", new { currency="VND", salePriceMinor="9007199254740993", costMinor="0", sellerFeeRate=0, otherCostsMinor="0", minimumMarginRate=0, vouchers=Array.Empty<object>() }, "int64-quote"); await AssertSuccess(quote);
        var result = JsonSerializer.Deserialize<JsonElement>(await quote.Content.ReadAsStringAsync());
        Assert.Equal("9007199254740993", result.GetProperty("netRevenueMinor").GetString()); Assert.Equal("9007199254740993", result.GetProperty("contributionMinor").GetString());
        var negative = await Post(client, "/api/pim/price-quote", new { currency="VND", salePriceMinor="1", costMinor="9223372036854775807", sellerFeeRate=0, otherCostsMinor="9223372036854775807", minimumMarginRate=0, vouchers=Array.Empty<object>() }, "int64-negative"); await AssertSuccess(negative);
        Assert.Equal("-18446744073709551613", JsonSerializer.Deserialize<JsonElement>(await negative.Content.ReadAsStringAsync()).GetProperty("contributionMinor").GetString());
        var invalid = JsonSerializer.SerializeToNode(Product("INT64-INVALID", true))!; invalid["costMinor"] = 9007199254740992L;
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(client, "/api/pim/products", invalid, "int64-unsafe-number")).StatusCode);
    }

}
