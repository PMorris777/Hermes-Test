using InventoryAggregator.Models;

namespace InventoryAggregator.Services
{
    /// <summary>
    /// Pure business logic for aggregating inventory records by category.
    /// No HTTP dependencies—receives a collection of records and returns aggregated results.
    /// </summary>
    public class InventoryAggregationService
    {
        /// <summary>
        /// Aggregates inventory records by category.
        /// </summary>
        /// <param name="records">The raw records from the API (must be non-null).</param>
        /// <returns>A list of category aggregates (empty list if no records).</returns>
        public List<CategoryAggregate> AggregateRecords(IEnumerable<Record> records)
        {
            var result = records
                .Where(r => r.Quantity > 0)
                .GroupBy(r => r.Category)
                .Select(group => new CategoryAggregate
                {
                    Category = group.Key,
                    TotalInventoryValue = group.Sum(r => r.Price * r.Quantity),
                    AvailableRecordCount = group.Count(),
                    MostRecentlyUpdated = FindMostRecentlyUpdated(group)
                })
                .OrderBy(c => c.Category)
                .ToList();

            return result;
        }

        /// <summary>
        /// Finds the most recently updated record within a group, comparing ISO 8601 timestamps.
        /// </summary>
        private MostRecentlyUpdated? FindMostRecentlyUpdated(IGrouping<string, Record> group)
        {
            var mostRecent = group
                .OrderByDescending(r => ParseDateTime(r.LastUpdated))
                .FirstOrDefault();

            if (mostRecent == null)
                return null;

            return new MostRecentlyUpdated
            {
                RecordId = mostRecent.Id,
                Name = mostRecent.Name,
                LastUpdated = mostRecent.LastUpdated
            };
        }

        /// <summary>
        /// Parses an ISO 8601 datetime string to DateTime for comparison.
        /// Handles both UTC (Z suffix) and timezone-offset formats.
        /// </summary>
        private DateTime ParseDateTime(string isoString)
        {
            if (string.IsNullOrWhiteSpace(isoString))
                return DateTime.MinValue;

            if (DateTime.TryParse(isoString, null, System.Globalization.DateTimeStyles.RoundtripKind, out var result))
                return result;

            return DateTime.MinValue;
        }
    }
}
