namespace InventoryAggregator.Services
{
    /// <summary>
    /// Encapsulates hand-written retry logic with exponential backoff.
    /// No external resilience libraries (Polly) - all logic is explicit.
    /// </summary>
    public class RetryPolicy
    {
        private readonly int _maxRetries;
        private readonly int _initialDelayMs;

        /// <summary>
        /// Creates a retry policy with exponential backoff.
        /// </summary>
        /// <param name="maxRetries">Maximum number of retry attempts (default: 3)</param>
        /// <param name="initialDelayMs">Initial delay in milliseconds (default: 1000ms = 1 second)</param>
        public RetryPolicy(int maxRetries = 3, int initialDelayMs = 1000)
        {
            _maxRetries = maxRetries;
            _initialDelayMs = initialDelayMs;
        }

        /// <summary>
        /// Executes an async operation with automatic retry on transient failures.
        /// </summary>
        /// <typeparam name="T">Return type of the operation</typeparam>
        /// <param name="operation">The async operation to execute</param>
        /// <param name="isTransient">Function to determine if an exception is transient (retryable)</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Result of the operation if successful</returns>
        /// <exception cref="OperationCanceledException">If cancelled</exception>
        /// <exception cref="Exception">The last exception if all retries exhausted</exception>
        public async Task<T> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            Func<Exception, bool> isTransient,
            CancellationToken cancellationToken = default)
        {
            int attemptNumber = 0;
            Exception? lastException = null;

            while (attemptNumber <= _maxRetries)
            {
                try
                {
                    return await operation(cancellationToken);
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    attemptNumber++;

                    // If not transient, fail immediately
                    if (!isTransient(ex))
                        throw;

                    // If retries exhausted, fail
                    if (attemptNumber > _maxRetries)
                        throw;

                    // Calculate exponential backoff: 1s, 2s, 4s, etc.
                    int delayMs = _initialDelayMs * (int)Math.Pow(2, attemptNumber - 1);
                    await Task.Delay(delayMs, cancellationToken);
                }
            }

            throw lastException ?? new OperationCanceledException("Retry policy exhausted");
        }

        /// <summary>
        /// Determines if an HTTP status code is transient (should be retried).
        /// </summary>
        public static bool IsTransientStatusCode(int statusCode)
        {
            return statusCode switch
            {
                408 => true,  // Request Timeout
                429 => true,  // Too Many Requests (rate limit)
                500 => true,  // Internal Server Error
                502 => true,  // Bad Gateway
                503 => true,  // Service Unavailable
                504 => true,  // Gateway Timeout
                _ => false
            };
        }

        /// <summary>
        /// Determines if an exception is transient based on its type and properties.
        /// </summary>
        public static bool IsTransientException(Exception ex)
        {
            if (ex is ApiResponseException apiEx && apiEx.StatusCode is int statusCode)
                return IsTransientStatusCode(statusCode);

            // Timeout is transient
            if (ex is TimeoutException)
                return true;

            // HTTP request exceptions with transient status codes
            if (ex is HttpRequestException httpEx)
            {
                if (httpEx.StatusCode.HasValue)
                    return IsTransientStatusCode((int)httpEx.StatusCode);

                // Network-level errors are transient
                if (ex.InnerException is TimeoutException or IOException)
                    return true;
            }

            return false;
        }
    }
}
