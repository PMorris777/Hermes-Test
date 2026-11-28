namespace InventoryAggregator.Models
{
    /// <summary>
    /// Represents a single inventory record from the Prolog Mobile API.
    /// </summary>
    public class Record
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public string LastUpdated { get; set; } = string.Empty;
    }
}
