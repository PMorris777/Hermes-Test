using InventoryAggregator.Models;

namespace InventoryAggregator.Services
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
        /// Uses parallel requests for efficiency after fetching the first page.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token for the operation.</param>
        /// <returns>Collection of all records from all pages.</returns>
        /// <exception cref="ApiCommunicationException">When network communication fails after retries.</exception>
        /// <exception cref="ApiResponseException">When API returns unexpected response format or status codes.</exception>
        Task<IEnumerable<Record>> GetAllRecordsAsync(CancellationToken cancellationToken = default);
    }
}
