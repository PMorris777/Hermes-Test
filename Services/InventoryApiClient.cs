using InventoryAggregator.Configuration;
using InventoryAggregator.Models;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace InventoryAggregator.Services
{
    /// <summary>
    /// Fetches inventory records from the Prolog Mobile API.
    /// Handles pagination (sequential fetch of first page, then parallel fetch of remaining).
    /// Implements hand-written retry logic with exponential backoff for transient failures.
    /// </summary>
    public class InventoryApiClient : IInventoryApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly InventoryApiSettings _settings;
        private readonly RetryPolicy _retryPolicy;
        private readonly ILogger<InventoryApiClient> _logger;

        public InventoryApiClient(
            HttpClient httpClient,
            IOptions<InventoryApiSettings> settings,
            ILogger<InventoryApiClient> logger)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _retryPolicy = new RetryPolicy(
                maxRetries: _settings.MaxRetries,
                initialDelayMs: _settings.RetryDelayMs);
        }

        /// <summary>
        /// Fetches all records from the API, handling pagination and retries internally.
        /// Strategy:
        /// 1. Fetch first page to determine total pages
        /// 2. Fetch all remaining pages in parallel for efficiency
        /// 3. Combine results and return
        /// </summary>
        public async Task<IEnumerable<Record>> GetAllRecordsAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting fetch of all inventory records");

            try
            {
                // Fetch first page to get total page count
                var firstPageResponse = await FetchPageWithRetryAsync(1, cancellationToken);
                var allRecords = new List<Record>(firstPageResponse.Records);

                _logger.LogInformation(
                    "First page fetched. Total pages: {TotalPages}, Total records: {TotalRecords}",
                    firstPageResponse.TotalPages,
                    firstPageResponse.TotalRecords);

                // If more pages exist, fetch them in parallel
                if (firstPageResponse.TotalPages > 1)
                {
                    var remainingPageNumbers = Enumerable
                        .Range(2, firstPageResponse.TotalPages - 1)
                        .ToList();

                    _logger.LogInformation("Fetching {RemainingPages} remaining pages in parallel",
                        remainingPageNumbers.Count);

                    // Create tasks for all remaining pages
                    var pageTasks = remainingPageNumbers
                        .Select(pageNum => FetchPageWithRetryAsync(pageNum, cancellationToken))
                        .ToList();

                    // Wait for all pages to complete
                    var remainingResponses = await Task.WhenAll(pageTasks);

                    // Combine all records
                    foreach (var response in remainingResponses)
                    {
                        allRecords.AddRange(response.Records);
                    }

                    _logger.LogInformation("All pages fetched successfully. Total records collected: {RecordCount}",
                        allRecords.Count);
                }

                return allRecords;
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex, "Fetch operation was cancelled");
                throw new ApiCommunicationException("API fetch operation was cancelled", ex);
            }
            catch (ApiCommunicationException)
            {
                throw;
            }
            catch (ApiResponseException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error fetching records from API");
                throw new ApiCommunicationException("Unexpected error fetching records from API", ex);
            }
        }

        /// <summary>
        /// Fetches a single page with automatic retries on transient failures.
        /// </summary>
        private async Task<ApiResponse> FetchPageWithRetryAsync(int pageNumber, CancellationToken cancellationToken)
        {
            return await _retryPolicy.ExecuteAsync(
                operation: async (ct) => await FetchPageAsync(pageNumber, ct),
                isTransient: RetryPolicy.IsTransientException,
                cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Makes the actual HTTP request for a single page (no retries at this level).
        /// </summary>
        private async Task<ApiResponse> FetchPageAsync(int pageNumber, CancellationToken cancellationToken)
        {
            var url = BuildRequestUrl(pageNumber);

            _logger.LogDebug("Requesting page {PageNumber} from {Url}", pageNumber, url);

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Add("X-Api-Key", _settings.ApiKey);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(_settings.TimeoutSeconds));

                var response = await _httpClient.SendAsync(request, cts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("API returned status {StatusCode} for page {PageNumber}",
                        response.StatusCode, pageNumber);

                    throw new ApiResponseException(
                        $"API returned status {response.StatusCode}: {response.ReasonPhrase}",
                        (int)response.StatusCode);
                }

                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var apiResponse = JsonSerializer.Deserialize<ApiResponse>(content,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (apiResponse == null)
                {
                    throw new ApiResponseException("API response deserialization resulted in null");
                }

                _logger.LogDebug("Page {PageNumber} fetched successfully with {RecordCount} records",
                    pageNumber, apiResponse.Records.Count);

                return apiResponse;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "HTTP request exception for page {PageNumber}", pageNumber);
                throw;
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "JSON deserialization error for page {PageNumber}", pageNumber);
                throw new ApiResponseException($"Invalid JSON response for page {pageNumber}", ex);
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogWarning(ex, "Request timeout for page {PageNumber}", pageNumber);
                throw;
            }
        }

        /// <summary>
        /// Builds the request URL with query parameters.
        /// </summary>
        private string BuildRequestUrl(int pageNumber)
        {
            var baseUrl = _settings.BaseUrl.TrimEnd('/');
            return $"{baseUrl}/api/records?page={pageNumber}&pageSize={_settings.PageSize}";
        }
    }
}
