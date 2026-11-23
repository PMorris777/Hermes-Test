using HermesTest.Models;
using HermesTest.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace HermesTest.Controllers
{
    /// <summary>
    /// Provides HTTP endpoints for inventory aggregation operations.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    public class InventoryController : ControllerBase
    {
        private readonly IInventoryApiClient _apiClient;
        private readonly InventoryAggregationService _aggregationService;
        private readonly ILogger<InventoryController> _logger;

        public InventoryController(
            IInventoryApiClient apiClient,
            InventoryAggregationService aggregationService,
            ILogger<InventoryController> logger)
        {
            _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
            _aggregationService = aggregationService ?? throw new ArgumentNullException(nameof(aggregationService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Gets aggregated inventory records grouped by category.
        /// </summary>
        /// <returns>Aggregated inventory data with categories, values, and most recently updated items</returns>
        [HttpGet("aggregated")]
        public async Task<IActionResult> GetAggregatedInventory()
        {
            try
            {
                _logger.LogInformation("Received request for aggregated inventory");

                // Fetch all records from the Prolog API
                var records = await _apiClient.GetAllRecordsAsync();

                // Aggregate records by category
                var aggregated = _aggregationService.AggregateRecords(records);

                _logger.LogInformation("Successfully aggregated {CategoryCount} categories", aggregated.Count);

                // Return success response
                var result = new AggregationResult { Categories = aggregated };
                return Ok(ResponseEnvelope<AggregationResult>.Success(result));
            }
            catch (ApiCommunicationException ex)
            {
                // Network/connectivity error -> log and return 503
                _logger.LogError(ex, "API communication failed");
                return StatusCode(503, ResponseEnvelope<AggregationResult>.Failure("Service unavailable: Unable to reach the inventory service"));
            }
            catch (ApiResponseException ex)
            {
                // Bad response/parsing error -> log and return 502
                _logger.LogError(ex, "API returned invalid response (Status: {StatusCode})", ex.StatusCode);
                return StatusCode(502, ResponseEnvelope<AggregationResult>.Failure("Bad gateway: Invalid response from the inventory service"));
            }
            catch (Exception ex)
            {
                // Unexpected error -> log and return 500
                _logger.LogError(ex, "Unexpected error during aggregation");
                return StatusCode(500, ResponseEnvelope<AggregationResult>.Failure("Internal server error"));
            }
        }
    }
}
