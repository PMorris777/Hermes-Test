namespace InventoryAggregator.Models
{
    /// <summary>
    /// Generic API response envelope for all controller responses.
    /// Provides consistent structure with data and errors.
    /// </summary>
    /// <typeparam name="T">The type of data being returned</typeparam>
    public class ResponseEnvelope<T>
    {
        /// <summary>
        /// The actual response data (null on error)
        /// </summary>
        public T? Data { get; set; }

        /// <summary>
        /// Error message (null on success)
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Create a success response
        /// </summary>
        public static ResponseEnvelope<T> Success(T data) =>
            new() { Data = data, Error = null };

        /// <summary>
        /// Create an error response
        /// </summary>
        public static ResponseEnvelope<T> Failure(string error) =>
            new() { Data = default, Error = error };
    }
}
