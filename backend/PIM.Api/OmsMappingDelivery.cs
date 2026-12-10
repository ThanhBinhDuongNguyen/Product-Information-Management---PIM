using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PIM.Domain;
using PIM.Infrastructure;

namespace PIM.Api;

public sealed class OmsMappingDelivery(IServiceScopeFactory scopes, IHttpClientFactory clients,
    IConfiguration configuration, IHostEnvironment environment, ILogger<OmsMappingDelivery> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue<bool>("OmsIntegration:Enabled")) return;
        var token = configuration["OmsIntegration:Token"];
        var legalEntity = configuration["OmsIntegration:LegalEntityId"];
        var shop = configuration["OmsIntegration:ShopId"];
        if (!Uri.TryCreate(configuration["OmsIntegration:Endpoint"], UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttps && !(environment.IsDevelopment() && endpoint.IsLoopback && endpoint.Scheme == Uri.UriSchemeHttp)) ||
            !string.IsNullOrEmpty(endpoint.UserInfo) || string.IsNullOrWhiteSpace(token) ||
            string.IsNullOrWhiteSpace(legalEntity) || string.IsNullOrWhiteSpace(shop))
            throw new InvalidOperationException("Configure the OMS endpoint, token, legal entity and shop.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await DeliverAsync(scope.ServiceProvider.GetRequiredService<PimDbContext>(), endpoint, token,
                    legalEntity + ":" + shop, stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "OMS mapping delivery could not persist its result.");
            }
        }
    }

    private async Task DeliverAsync(PimDbContext db, Uri endpoint, string token, string scope, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var message = await db.OutboxMessages.Where(item => item.Type == "H03.ListingMappingPublished" &&
            item.Scope == scope && item.ProcessedAt == null && item.Attempts < 16 && item.NextAttemptUtcTicks <= now.UtcTicks)
            .OrderBy(item => item.NextAttemptUtcTicks).ThenBy(item => item.Attempts).ThenBy(item => item.Id).FirstOrDefaultAsync(ct);
        if (message is null) return;

        message.Attempts++;
        try
        {
            using var original = JsonDocument.Parse(message.PayloadJson);
            var envelope = original.RootElement;
            var data = envelope.GetProperty("data");
            var product = await db.Products.AsNoTracking().SingleAsync(item => item.Id == data.GetProperty("skuId").GetGuid(), ct);
            DateTimeOffset? effectiveUntil = null;
            if (data.GetProperty("status").GetString() == "WITHDRAWN")
            {
                var id = Guid.Parse(envelope.GetProperty("idempotencyKey").GetString()!.Split(':')[1]);
                effectiveUntil = await db.ChannelMappings.Where(item => item.Id == id).Select(item => item.EffectiveUntil).SingleAsync(ct)
                    ?? throw new InvalidOperationException("WITHDRAWAL_MISSING_EFFECTIVE_UNTIL");
            }
            else if (product.Status is not (ProductStatus.Approved or ProductStatus.Exported))
            {
                message.Attempts--;
                message.LastError = "AWAITING_PRODUCT_APPROVAL";
                message.NextAttemptUtcTicks = now.AddSeconds(10).UtcTicks;
                await db.SaveChangesAsync(ct);
                return;
            }

            var messageId = envelope.GetProperty("messageId").GetString();
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(new { @event = envelope, sku = product.Sku, productName = product.Name, effectiveUntil })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Nexus-Request", "1");
            using var response = await clients.CreateClient("oms-h03").SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                message.LastError = "HTTP_" + (int)response.StatusCode;
            else
            {
                using var ack = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                if (ack.RootElement.GetProperty("messageId").GetString() == messageId)
                {
                    message.ProcessedAt = DateTimeOffset.UtcNow;
                    message.LastError = null;
                }
                else message.LastError = "ACK_MISMATCH";
            }
        }
        catch (Exception error) when (!ct.IsCancellationRequested)
        {
            message.LastError = error is HttpRequestException or OperationCanceledException ? "DELIVERY_UNKNOWN" : "DELIVERY_INVALID";
            logger.LogWarning("OMS mapping {MessageId} was not acknowledged ({Error}).", message.Id, message.LastError);
        }
        if (message.ProcessedAt is null)
            message.NextAttemptUtcTicks = DateTimeOffset.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, message.Attempts))).UtcTicks;
        await db.SaveChangesAsync(ct);
    }
}
