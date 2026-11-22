using HermesTest.Models;

namespace HermesTest.Services
{
    /// <summary>
    /// Interface for fetching inventory records from the external API.
    /// Abstracts HTTP concerns from business logic.
    /// Implementations handle pagination, retries, and error recovery.
    /// </summary>
    public interface IInventoryApiClient
    {
        /// <summary>
        /// Fetches all inventory records from the API, handling pagination internally.
        /// Uses parallel requests for efficiency.
        /// </summary>
        /// <returns>An async enumerable stream of records.</returns>
        /// <exception cref="HttpRequestException">When the API is unreachable or returns errors.</exception>
        Task<IEnumerable<Record>> GetAllRecordsAsync();
    }
}
