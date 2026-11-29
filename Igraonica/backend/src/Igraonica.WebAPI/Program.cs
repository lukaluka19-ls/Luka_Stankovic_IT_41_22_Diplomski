using Igraonica.Application;
using Igraonica.Infrastructure;
using Igraonica.WebAPI.Extensions;
using Igraonica.WebAPI.Middleware;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg.ReadFrom.Configuration(ctx.Configuration));

// Svaki sloj registruje svoje servise kroz sopstvenu metodu prosirenja.
builder.Services.AddApplicationLayer();
builder.Services.AddInfrastructureLayer(builder.Configuration);
builder.Services.AddWebApiLayer(builder.Configuration);

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("Default")!);

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();
app.UseCors(WebApiExtensions.ClientCorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();
app.MapScalarApiReference();
app.MapControllers();
app.MapHealthChecks("/health");

// U razvoju se baza uvek azurira i puni probnim podacima. Van razvoja se to ukljucuje
// podesavanjima Database:ApplyMigrations i Database:Seed (npr. u docker-compose.yml).
var isDevelopment = app.Environment.IsDevelopment();
if (isDevelopment || app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
    await app.Services.ApplyMigrationsAsync(seed: isDevelopment || app.Configuration.GetValue<bool>("Database:Seed"));

app.Run();

public partial class Program;
