using Aegis.Api.Services;
using Aegis.Api.Services.AI;
using Aegis.Api.Services.Monitoring;
using Aegis.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register controllers
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddHostedService<ServerMonitoringBackgroundService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Register Aegis incident intelligence services
builder.Services.AddScoped<IncidentAnalysisService>();
builder.Services.AddScoped<SeverityCalculationService>();
builder.Services.AddScoped<IncidentRecommendationService>();
builder.Services.AddScoped<ServerMonitoringService>();
builder.Services.AddScoped<ServerIncidentDetectionService>();
builder.Services.AddScoped<GeminiAIService>();
builder.Services.AddScoped<IncidentAssessmentService>();
builder.Services.AddScoped<IncidentInvestigationService>();
builder.Services.AddScoped<MonitoringEngine>();
builder.Services.AddSingleton<FallbackAnalysisEngine>();

// Simulated monitoring engine state. Monitoring is STOPPED at startup unless
// Monitoring:AutoStart=true, so a deployment never generates incidents on its own.
builder.Services.AddSingleton(sp =>
{
    var config = builder.Configuration;
    var state = new MonitoringState
    {
        Interval = TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Monitoring:IntervalSeconds", 10), 3, 300)),
        NaturalAnomalyChance = Math.Clamp(config.GetValue("Monitoring:NaturalAnomalyChance", 0.03), 0, 1)
    };
    if (config.GetValue("Monitoring:AutoStart", false)) state.Start();
    return state;
});

// Register Swagger / OpenAPI
builder.Services.AddOpenApi();

// Register SQL Server database connection
builder.Services.AddDbContext<AegisDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

var app = builder.Build();

// Warn (do not fail) when the connected database is missing migrations, e.g. when
// a local run picks up a connection string for a database that was not upgraded.
// Read-only check; migrations are never applied automatically.
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AegisDbContext>();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    var server = db.Database.GetDbConnection().DataSource;
    if (pending.Count > 0)
    {
        app.Logger.LogWarning(
            "Database on {Server} is missing {Count} migration(s): {Migrations}. API calls that use new columns will fail until they are applied.",
            server, pending.Count, string.Join(", ", pending));
    }
    else
    {
        app.Logger.LogInformation("Database on {Server} is up to date.", server);
    }
}
catch (Exception ex)
{
    app.Logger.LogWarning("Could not verify database migrations at startup: {Message}", ex.Message);
}

// Configure HTTP request pipeline
// Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Serve Angular frontend files. index.html must always be revalidated so a new deployment
// is picked up immediately; the hashed main-*/styles-* bundles are safe to cache.
var spaStaticFiles = new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var headers = ctx.Context.Response.Headers;
        if (ctx.File.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase))
        {
            headers.CacheControl = "no-cache, no-store, must-revalidate";
            headers.Pragma = "no-cache";
            headers.Expires = "0";
        }
        else if (System.Text.RegularExpressions.Regex.IsMatch(ctx.File.Name, @"-[A-Z0-9]{8}\.(js|css)$"))
        {
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
    }
};
app.UseDefaultFiles();
app.UseStaticFiles(spaStaticFiles);

// app.UseHttpsRedirection();
app.UseCors("AllowAngular");

app.UseAuthorization();

// Map backend API controllers
app.MapControllers();

// Send Angular requests to index.html
app.MapFallbackToFile("index.html", spaStaticFiles);

app.Run();
