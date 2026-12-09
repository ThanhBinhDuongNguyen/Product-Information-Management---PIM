using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PIM.Api.Security;
using PIM.Application;
using PIM.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActor, CurrentActor>();
builder.Services.AddScoped<PimService>();
builder.Services.AddDbContext<PimDbContext>(options => options.UseSqlite(builder.Configuration.GetConnectionString("PimDb") ?? "Data Source=pim.db"));
builder.Services.AddControllers().AddJsonOptions(options => { options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase; options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)); });
builder.Services.AddProblemDetails(); builder.Services.AddEndpointsApiExplorer(); builder.Services.AddSwaggerGen();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => { options.Cookie.Name = "pim.session"; options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Strict; options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; }; options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; }; });
builder.Services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddCors(options => options.AddPolicy("pim", policy => policy.WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:3212"]).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();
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
app.UseSwagger(); app.UseSwaggerUI(); app.UseCors("pim"); app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/pim") && !HttpMethods.IsGet(context.Request.Method) && !context.Request.Path.StartsWithSegments("/api/pim/auth/login"))
    {
        var token = context.Request.Cookies["pim.csrf"]; if (string.IsNullOrWhiteSpace(token) || context.Request.Headers["X-CSRF-Token"] != token) { context.Response.StatusCode = 403; await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 403, Title = "CSRF_DENIED", Extensions = { ["code"] = "CSRF_DENIED", ["correlationId"] = context.TraceIdentifier } }); return; }
    }
    await next();
});
app.UseAuthorization(); app.MapControllers();
app.MapGet("/health", async (PimDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503))
    .AllowAnonymous();
using (var scope = app.Services.CreateScope()) await DevelopmentSeed.InitializeAsync(scope.ServiceProvider);
if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("DemoData:Enabled"))
    using (var demoScope = app.Services.CreateScope()) await UiDemoSeed.InitializeAsync(demoScope.ServiceProvider.GetRequiredService<PimDbContext>());
app.Run();
public partial class Program { }
