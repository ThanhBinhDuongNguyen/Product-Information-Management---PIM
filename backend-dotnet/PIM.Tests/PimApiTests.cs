using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
    static object Product(string sku) => new { legalEntityId = "DEMO-ENTITY", sku, name = "Test Product", family = "Footwear", uom = "EA", brandCode = "test", gtin = "0194253847625", netWeight = .2m, grossWeight = .3m, length = 10m, width = 5m, height = 3m, countryOfOrigin = "Vietnam", returnPolicy = "30-day return", contactEmail = "support@test.local", currency = "VND", costMinor = 10000L, salePriceMinor = 20000L, sellerFeeRate = .1m, voucherFundingMinor = 0L };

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
        var products = await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY"); var product = products[0]; var id = product.GetProperty("id").GetString();
        await AssertSuccess(await Post(client, $"/api/pim/products/{id}/submit-review", new { expectedVersion = product.GetProperty("version").GetInt32() }, "submit-seed"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Post(client, $"/api/pim/products/{id}/approve", new { expectedVersion = 3, acceptedWarnings = Array.Empty<string>() }, "self-approve")).StatusCode);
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
}
