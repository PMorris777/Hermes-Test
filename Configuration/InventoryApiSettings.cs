namespace InventoryAggregator.Configuration
{
    /// <summary>
    /// Configuration settings for the Inventory API client.
    /// Loaded from appsettings.json and user secrets.
    /// </summary>
    public class InventoryApiSettings
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;
        public int MaxRetries { get; set; } = 3;
        public int RetryDelayMs { get; set; } = 10000;
        public int TimeoutSeconds { get; set; } = 30;
        public int PageSize { get; set; } = 20;
    }
}
