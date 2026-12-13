using Prototype.Access;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PIM.Api.Security;
using PIM.Application;
using PIM.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("sign-in", context => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options => options.JsonSerializerOptions.MaxDepth = 32);
builder.Services.AddHttpContextAccessor();
builder.Services.AddDataProtection().SetApplicationName("Commerce.PIM")
    .PersistKeysToFileSystem(Directory.CreateDirectory(builder.Configuration["DataProtection:Path"] ?? Path.Combine(builder.Environment.ContentRootPath, ".data", "keys")));
builder.Services.AddScoped<ICurrentActor, CurrentActor>();
builder.Services.AddSingleton(new OperatorAccounts(builder.Configuration));
builder.Services.AddScoped<PimService>();
builder.Services.AddHttpClient("oms-h03", client => client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<PIM.Api.OmsMappingDelivery>();
builder.Services.AddDbContext<PimDbContext>(options => options.UseSqlite(builder.Configuration.GetConnectionString("PimDb") ?? "Data Source=pim.db"));
builder.Services.AddScoped<PIM.Api.NexusProductFilter>();
builder.Services.AddControllers(o=>o.Filters.AddService<PIM.Api.NexusProductFilter>()).AddJsonOptions(options => { options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase; options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)); options.JsonSerializerOptions.Converters.Add(new PIM.Api.MinorAmountStringConverter()); });
builder.Services.AddProblemDetails(); builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
var secureCookies = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-Token";
    options.Cookie.Name = "pim.antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = secureCookies;
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "pim.session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = secureCookies;
    options.ExpireTimeSpan = TimeSpan.FromHours(4);
    options.SlidingExpiration = false;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    options.Events.OnValidatePrincipal = async context =>
    {
        var accounts = context.HttpContext.RequestServices.GetRequiredService<OperatorAccounts>();
        if (accounts.IsCurrent(context.Principal) ||
            (builder.Environment.IsDevelopment() && !accounts.HasOperatorSession(context.Principal))) return;
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    };
});
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
    ?? (builder.Environment.IsDevelopment() ? ["http://localhost:3212"] : []);
builder.Services.AddCors(options => options.AddPolicy("pim", policy => policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 10_000_000;
});
builder.AddModuleAccess();
var app = builder.Build();
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/internal"))
            context.Response.Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    });
    await next();
});
app.UseRouting();
app.UseRateLimiter();
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var error = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error; var correlationId = context.TraceIdentifier;
    if (error is not null) app.Logger.LogError(error, "PIM request failed. CorrelationId: {CorrelationId}", correlationId);
    var (status, code, detail, extensions) = error switch
    {
        HoldException hold => (StatusCodes.Status422UnprocessableEntity, hold.Code, hold.Message, new Dictionary<string, object?> { ["reasons"] = hold.Reasons }),
        ConflictException conflict => (StatusCodes.Status409Conflict, "CONFLICT", conflict.Message, new Dictionary<string, object?>()),
        UnauthorizedAccessException denied when denied.Message == "AUTH_REQUIRED" => (StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", denied.Message, new Dictionary<string, object?>()),
        UnauthorizedAccessException denied => (StatusCodes.Status403Forbidden, denied.Message, "Access denied.", new Dictionary<string, object?>()),
        ArgumentException argument => (StatusCodes.Status400BadRequest, "VALIDATION_ERROR", argument.Message, new Dictionary<string, object?>()),
        DbUpdateException => (StatusCodes.Status409Conflict, "CONFLICT", "Concurrent write or unique constraint conflict.", new Dictionary<string, object?>()),
        _ => (StatusCodes.Status500InternalServerError, "UNEXPECTED", "An unexpected error occurred.", new Dictionary<string, object?>())
    };
    extensions["code"] = code; extensions["correlationId"] = correlationId; context.Response.StatusCode = status; await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = code, Detail = detail, Extensions = { ["code"] = code, ["correlationId"] = correlationId, ["reasons"] = extensions.GetValueOrDefault("reasons") } });
}));
if (app.Environment.IsDevelopment()) { app.UseSwagger(); app.UseSwaggerUI(); }
app.UseCors("pim"); app.UseAuthentication(); app.UsePrototypeAccess();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        context.Request.Path.StartsWithSegments("/api/pim") &&
        context.Request.Method is not ("GET" or "HEAD" or "OPTIONS") &&
        context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
    {
        try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = 403;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 403, Title = "CSRF_DENIED", Extensions = { ["code"] = "CSRF_DENIED", ["correlationId"] = context.TraceIdentifier } });
            return;
        }
    }
    await next();
});
app.UseAuthorization(); app.MapControllers();
app.MapGet("/health", async (PimDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503))
    .AllowAnonymous();
using (var scope = app.Services.CreateScope())
{
    await DevelopmentSeed.InitializeAsync(scope.ServiceProvider, seedDemo: app.Environment.IsDevelopment());
    var db = scope.ServiceProvider.GetRequiredService<PimDbContext>();
    foreach (var (legalEntity, shop) in app.Services.GetRequiredService<OperatorAccounts>().Scopes)
    {
        if (!await db.SourceAuthorities.AnyAsync(item => item.LegalEntityId == legalEntity && item.ShopId == shop))
            db.SourceAuthorities.Add(new PIM.Domain.SourceAuthority
            {
                Id = Guid.NewGuid(), LegalEntityId = legalEntity, ShopId = shop,
                Mode = PIM.Domain.SourceMode.Standalone, Version = 1, Checkpoint = "operator-config"
            });
    }
    await db.SaveChangesAsync();
}
if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("DemoData:Enabled"))
    using (var demoScope = app.Services.CreateScope()) { var demoDb=demoScope.ServiceProvider.GetRequiredService<PimDbContext>();await UiDemoSeed.InitializeAsync(demoDb);await PackagingDemoSeed.InitializeAsync(demoDb); }
app.Run();
public partial class Program { }
