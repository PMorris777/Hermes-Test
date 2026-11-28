namespace InventoryAggregator.Models
{
    /// <summary>
    /// Represents the most recently updated record within a category.
    /// Used in the CategoryAggregate response.
    /// </summary>
    public class MostRecentlyUpdated
    {
        public int RecordId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string LastUpdated { get; set; } = string.Empty;
    }
}
