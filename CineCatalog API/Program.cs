using Serilog;
using CineCatalog_API.Application;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Extensions;
using CineCatalog_API.Infrastructure;
using CineCatalog_API.Middlewares;
using CineCatalog_API.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using System;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// Configure Serilog from appsettings.json
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddControllers();

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("DefaultPolicy", policy =>
    {
        var frontendUrl = builder.Configuration["FrontendUrl"] ?? "http://localhost:52011";
        policy.WithOrigins(frontendUrl)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Configure Rate Limiting by IP
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = Microsoft.AspNetCore.Http.StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth-limiter", httpContext =>
    {
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            ?? httpContext.Request.Headers["X-Forwarded-For"].ToString()
            ?? "anonymous";

        return RateLimitPartition.GetFixedWindowLimiter(ipAddress, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

var refreshDurationValue = builder.Configuration["Jwt:RefreshTokenDurationInDays"] ?? "7";
if (!double.TryParse(refreshDurationValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var refreshDurationDays)
    || refreshDurationDays <= 0)
{
    throw new InvalidOperationException("Jwt:RefreshTokenDurationInDays must be a positive number.");
}

builder.Services.AddApplication(
    new AuthSessionOptions { RefreshTokenDurationDays = refreshDurationDays },
    new CatalogSyncPolicy
    {
        DefaultWatchRegion = builder.Configuration["Tmdb:WatchRegion"] ?? "BR"
    });
builder.Services.AddInfrastructure(builder.Configuration);

// Configure Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "CineCatalog API v1");
    });
}
else
{
    app.UseHsts();
}

// Global Exception Handler Middleware
app.UseMiddleware<GlobalExceptionMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");

    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    }

    await next();
});

app.UseHttpsRedirection();
app.UseCors("DefaultPolicy");
app.UseRateLimiter();

// Authentication & Authorization (Critical order!)
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Redirect Root URL to Swagger UI
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();

// Apply database migrations and seed data
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    try
    {
        await DbInitializer.InitializeAsync(services);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocorreu um erro ao migrar ou semear o banco de dados.");
    }
}

try
{
    Log.Information("Iniciando CineCatalog API...");
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "A CineCatalog API falhou ao iniciar.");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program;
