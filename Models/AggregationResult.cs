namespace InventoryAggregator.Models
{
    /// <summary>
    /// Represents the complete aggregation response returned to the client.
    /// Wraps the list of category aggregates.
    /// </summary>
    public class AggregationResult
    {
        public List<CategoryAggregate> Categories { get; set; } = new();
    }
}
