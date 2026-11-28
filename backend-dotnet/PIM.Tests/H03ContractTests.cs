using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace PIM.Tests;

public sealed class H03ContractTests
{
    [Fact]
    public async Task Mapping_change_writes_a_traceable_H03_v2_outbox_event()
    {
        await using var factory = new PimFactory();
        using var client = factory.CreateClient();
        await PimApiTestSupport.Login(client, "editor");
        var products = await client.GetFromJsonAsync<JsonElement>("/api/pim/products?legalEntityId=DEMO-ENTITY");
        var productId = products[0].GetProperty("id").GetString();
        client.DefaultRequestHeaders.Add("Idempotency-Key", "h03-mapping-1");
        var response = await client.PostAsJsonAsync("/api/pim/mappings", new { legalEntityId = "DEMO-ENTITY", productId, channel = "TIKTOK", shopId = "SHOP-DEMO", listingId = "LIST-H03", variantId = "VAR-H03", effectiveAt = "2026-11-27T00:00:00Z", uom = "EA" });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        await PimApiTestSupport.Login(client, "admin");
        var outbox = await client.GetFromJsonAsync<JsonElement>("/api/pim/outbox?legalEntityId=DEMO-ENTITY");
        var message = outbox.EnumerateArray().Single(x => x.GetProperty("type").GetString() == "H03.ListingMappingPublished");
        var payload = JsonDocument.Parse(message.GetProperty("payloadJson").GetString()!).RootElement;
        Assert.Equal("H03", payload.GetProperty("contractId").GetString());
        Assert.Equal(2, payload.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("EVENT", payload.GetProperty("kind").GetString());
        Assert.Equal("PIM", payload.GetProperty("source").GetString());
        Assert.Equal("OMS", payload.GetProperty("target").GetString());
        Assert.Equal("TIKTOK", payload.GetProperty("data").GetProperty("channel").GetString());
        Assert.EndsWith("Z", payload.GetProperty("occurredAt").GetString());
    }
}

public static class PimApiTestSupport
{
    public static async Task Login(HttpClient client, string user)
    {
        var response = await client.PostAsJsonAsync("/api/pim/auth/login", new { username = user, password = "PimDemo!2026" });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Remove("X-CSRF-Token");
        client.DefaultRequestHeaders.Add("X-CSRF-Token", body.GetProperty("csrfToken").GetString());
    }
}
