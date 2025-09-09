using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using sioms_mcp.Extensions;
using sioms_mcp.Tools;

var builder = Host.CreateApplicationBuilder(args);

// Configure logging to go to stderr for MCP compatibility
builder.Logging.AddConsole(consoleLogOptions =>
{
    consoleLogOptions.LogToStandardErrorThreshold = LogLevel.Trace;
});

// Add configuration from appsettings.json
var appDir = AppContext.BaseDirectory;
var configPath = Path.Combine(appDir, "appsettings.json");
builder.Configuration.AddJsonFile(configPath, optional: false, reloadOnChange: true);

// Register SIOMS services
builder.Services.AddSiomsServices(builder.Configuration);

// Register MCP tool classes
builder.Services.AddScoped<InventoryTools>();
builder.Services.AddScoped<StockManagementTools>();
builder.Services.AddScoped<ProductTools>();
builder.Services.AddScoped<WarehouseTools>();

// Configure MCP server
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

var host = builder.Build();

// Validate configuration on startup
try
{
    var configService = host.Services.GetRequiredService<sioms_mcp.Services.ConfigurationService>();
    var logger = host.Services.GetRequiredService<ILogger<Program>>();
    
    if (!configService.IsValid())
    {
        var errors = configService.GetValidationErrors();
        logger.LogError("Configuration validation failed: {Errors}", string.Join(", ", errors));
        logger.LogInformation("Please update appsettings.json with valid SIOMS API configuration:");
        logger.LogInformation("- SiomsApi:BaseUrl (e.g., 'http://localhost:5000')");
        logger.LogInformation("- SiomsApi:Username (your SIOMS username)");
        logger.LogInformation("- SiomsApi:Password (your SIOMS password)");
        Environment.Exit(1);
    }

    logger.LogInformation("SIOMS MCP Server starting...");
    logger.LogInformation("API Base URL: {BaseUrl}", configService.BaseUrl);
    logger.LogInformation("Username: {Username}", configService.Username);
    
    await host.RunAsync();
}
catch (Exception ex)
{
    var logger = host.Services.GetRequiredService<ILogger<Program>>();
    logger.LogCritical(ex, "Failed to start SIOMS MCP Server");
    Environment.Exit(1);
}