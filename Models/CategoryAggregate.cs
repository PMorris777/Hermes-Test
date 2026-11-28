namespace InventoryAggregator.Models
{
    /// <summary>
    /// Represents the aggregated inventory data for a single category.
    /// This is the main unit of response returned to the client.
    /// </summary>
    public class CategoryAggregate
    {
        public string Category { get; set; } = string.Empty;
        public decimal TotalInventoryValue { get; set; }
        public int AvailableRecordCount { get; set; }
        public MostRecentlyUpdated? MostRecentlyUpdated { get; set; }
    }
}
