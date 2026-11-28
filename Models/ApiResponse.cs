namespace InventoryAggregator.Models
{
    /// <summary>
    /// Represents the paginated response from the Prolog Mobile API.
    /// </summary>
    public class ApiResponse
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalRecords { get; set; }
        public int TotalPages { get; set; }
        public List<Record> Records { get; set; } = new();
    }
}
