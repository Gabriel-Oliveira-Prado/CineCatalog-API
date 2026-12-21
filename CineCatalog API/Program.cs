using Hangfire;
using CineCatalog_API.Application.Administration;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Monitoring;
using Microsoft.AspNetCore.ResponseCompression;
using CineCatalog_API.Application.Ports;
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

// Lê níveis e destinos dos logs da configuração de cada ambiente.
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .CreateLogger();

builder.Host.UseSerilog();

// Registra os controladores HTTP antes de montar a aplicação.
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<AdminSession>();
builder.Services.AddScoped<RefreshPopularCatalog>();
builder.Services.AddSingleton<RequestStats>();
builder.Services.AddSingleton<AdminSummary>();
builder.Services.AddCatalogTracing(builder.Configuration);
builder.Services.AddResponseCompression();

// Permite que apenas a origem configurada envie requisições com cookies.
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

// Limita tentativas de autenticação por IP; ao atingir o limite, responde com HTTP 429.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = Microsoft.AspNetCore.Http.StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("admin-maintenance", limit =>
    {
        limit.PermitLimit = 6;
        limit.Window = TimeSpan.FromMinutes(1);
    });
    // Reserva capacidade para login e moderação mesmo durante picos de leitura.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        HttpMethods.IsGet(context.Request.Method) &&
        (context.Request.Path.StartsWithSegments("/api/movies") || context.Request.Path.StartsWithSegments("/api/films"))
            ? RateLimitPartition.GetConcurrencyLimiter("catalog", _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = 48, QueueLimit = 64, QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            })
            : RateLimitPartition.GetNoLimiter("other"));
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "3";
        return ValueTask.CompletedTask;
    };
    options.AddPolicy("behavior",ctx=>RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "local",_=>new FixedWindowRateLimiterOptions{PermitLimit=100,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
    options.AddPolicy("auth-limiter", httpContext =>
    {
        var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString()
            ?? httpContext.Request.Headers["X-Forwarded-For"].ToString()
            ?? "anonymous";

        // Visitas anônimas podem tentar renovar uma sessão sem consumir tentativas de login.
        var operation = httpContext.GetEndpoint()?.DisplayName ?? "auth";
        return RateLimitPartition.GetFixedWindowLimiter((ipAddress, operation), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

// Valida a duração da renovação antes de registrar as políticas de sessão.
var refreshDurationValue = builder.Configuration["Jwt:RefreshTokenDurationInDays"] ?? "30";
if (!double.TryParse(refreshDurationValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var refreshDurationDays)
    || refreshDurationDays <= 0)
{
    throw new InvalidOperationException("Jwt:RefreshTokenDurationInDays must be a positive number.");
}

// Conecta os casos de uso às portas; a infraestrutura fornece banco e integrações.
builder.Services.AddApplication(
    new AuthSessionOptions { RefreshTokenDurationDays = refreshDurationDays },
    new CatalogSyncPolicy
    {
        DefaultWatchRegion = builder.Configuration["Tmdb:WatchRegion"] ?? "BR"
    });
builder.Services.AddInfrastructure(builder.Configuration);

// O agendador compartilha o SQL Server, sem painel de tarefas exposto na Web.
var scheduled = !builder.Environment.IsEnvironment("Testing");
var indexEnabled = !string.IsNullOrWhiteSpace(builder.Configuration["Search:Url"])
    && !string.IsNullOrWhiteSpace(builder.Configuration["Search:Key"]);
if (scheduled)
{
    builder.Services.AddHangfire(config => config
        .UseSimpleAssemblyNameTypeSerializer().UseRecommendedSerializerSettings()
        .UseSqlServerStorage(builder.Configuration.GetConnectionString("DefaultConnection")));
    builder.Services.AddHangfireServer(options => options.WorkerCount = 1);
}

// Registra a documentação dos contratos HTTP.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();

// Expõe a interface de documentação em desenvolvimento e ativa HSTS fora dele.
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

// Captura falhas antes dos demais componentes para padronizar as respostas de erro.
app.Use(app.Services.GetRequiredService<RequestStats>().Observe);
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseWhen(c => c.Request.Path.StartsWithSegments("/api/films") || c.Request.Path.StartsWithSegments("/api/movies"),
    branch => branch.UseResponseCompression());

// Restringe incorporação, permissões e interpretação de conteúdo das respostas.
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

// Primeiro identifica a sessão; só depois aplica as regras de acesso.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Encaminha a raiz à documentação, disponível em desenvolvimento.
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();

// Em execução normal, aplica migrações e inicializa o catálogo antes de receber tráfego.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    try
    {
        await DbInitializer.InitializeAsync(services);
        // Os populares são atualizados mesmo quando o índice de busca é opcional.
        var scheduler = services.GetRequiredService<IRecurringJobManager>();
        scheduler.AddOrUpdate<RefreshPopularCatalog>("catalog-popular",
            task => task.RunAsync(CancellationToken.None), "*/30 * * * *");
        services.GetRequiredService<IBackgroundJobClient>()
            .Enqueue<RefreshPopularCatalog>(task => task.RunAsync(CancellationToken.None));
        if (indexEnabled)
        {
            var jobs = services.GetRequiredService<IRecurringJobManager>();
            jobs.AddOrUpdate<ICatalogIndex>("catalog-index",
                index => index.RefreshAsync(CancellationToken.None), Cron.Hourly());
            services.GetRequiredService<IBackgroundJobClient>()
                .Enqueue<ICatalogIndex>(index => index.RefreshAsync(CancellationToken.None));
        }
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
