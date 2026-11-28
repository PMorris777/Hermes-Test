namespace InventoryAggregator.Services
{
    /// <summary>
    /// Base exception for inventory API errors.
    /// </summary>
    public class InventoryApiException : Exception
    {
        public InventoryApiException(string message) : base(message) { }
        public InventoryApiException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Thrown when API communication fails (network, timeouts, etc.).
    /// These are considered transient and may be retried.
    /// </summary>
    public class ApiCommunicationException : InventoryApiException
    {
        public ApiCommunicationException(string message) : base(message) { }
        public ApiCommunicationException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Thrown when the API returns an unexpected or invalid response.
    /// </summary>
    public class ApiResponseException : InventoryApiException
    {
        public int? StatusCode { get; set; }

        public ApiResponseException(string message) : base(message) { }
        public ApiResponseException(string message, int statusCode) : base(message)
        {
            StatusCode = statusCode;
        }
        public ApiResponseException(string message, Exception inner) : base(message, inner) { }
    }
}
