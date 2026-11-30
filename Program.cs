using InventoryAggregator.Configuration;
using InventoryAggregator.Services;

var builder = WebApplication.CreateBuilder(args);

// Load configuration from appsettings.json and user secrets
builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddUserSecrets<Program>(optional: true);

// Add services to the DI container
builder.Services.Configure<InventoryApiSettings>(
    builder.Configuration.GetSection("InventoryApi"));

builder.Services.AddHttpClient<IInventoryApiClient, InventoryApiClient>();
builder.Services.AddScoped<InventoryAggregationService>();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.WriteIndented = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

await app.RunAsync();
