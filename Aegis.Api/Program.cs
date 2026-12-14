using Aegis.Api.Services;
using Aegis.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Register controllers
builder.Services.AddControllers();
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

// Register Swagger / OpenAPI
builder.Services.AddOpenApi();

// Register SQL Server database connection
builder.Services.AddDbContext<AegisDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

var app = builder.Build();

// Configure HTTP request pipeline
// Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Serve Angular frontend files
app.UseDefaultFiles();
app.UseStaticFiles();

// app.UseHttpsRedirection();
app.UseCors("AllowAngular");

app.UseAuthorization();

// Map backend API controllers
app.MapControllers();

// Send Angular requests to index.html
app.MapFallbackToFile("index.html");

app.Run();
