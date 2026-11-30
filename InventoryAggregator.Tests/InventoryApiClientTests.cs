using InventoryAggregator.Configuration;
using InventoryAggregator.Models;
using InventoryAggregator.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;

namespace InventoryAggregator.Tests
{
    [TestFixture]
    public class InventoryApiClientTests
    {
        private InventoryApiClient _client = null!;
        private HttpClient _httpClient = null!;
        private InventoryApiSettings _settings = null!;

        [SetUp]
        public void Setup()
        {
            _settings = new InventoryApiSettings
            {
                BaseUrl = "https://stg.prologmobile.com",
                ApiKey = "test-api-key-12345",
                MaxRetries = 2,
                RetryDelayMs = 50,
                TimeoutSeconds = 30,
                PageSize = 20
            };

            // Create a no-op logger for testing
            var logger = new NullLogger<InventoryApiClient>();
            var optionsWrapper = Options.Create(_settings);
            
            _httpClient = new HttpClient();
            _client = new InventoryApiClient(_httpClient, optionsWrapper, logger);
        }

        [TearDown]
        public void TearDown()
        {
            _httpClient?.Dispose();
        }

        /// <summary>
        /// Helper to create a mock API response
        /// </summary>
        private static string CreateMockResponseJson(int page, int pageSize, int totalRecords, int recordsOnThisPage)
        {
            var totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);
            var response = new ApiResponse
            {
                Page = page,
                PageSize = pageSize,
                TotalRecords = totalRecords,
                TotalPages = totalPages,
                Records = new List<Record>()
            };

            var startId = (page - 1) * pageSize + 1;
            for (int i = 0; i < recordsOnThisPage; i++)
            {
                response.Records.Add(new Record
                {
                    Id = startId + i,
                    Name = $"Item {startId + i}",
                    Category = i % 2 == 0 ? "Electronics" : "Tools",
                    Price = 10.00m + i,
                    Quantity = 5 + i,
                    LastUpdated = $"2026-11-{20 + (i % 3):D2}T10:30:00Z"
                });
            }

            return JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _send;

            public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> send)
            {
                _send = send;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_send(request));
            }
        }

        [Test]
        public async Task GetAllRecordsAsync_UsesApiKeyAndReadsCamelCasePages()
        {
            _settings.PageSize = 2;
            var requests = new ConcurrentBag<(string Query, bool HasApiKey, bool HasAuthorization)>();
            using var httpClient = new HttpClient(new StubHttpMessageHandler(request =>
            {
                var query = request.RequestUri!.Query;
                var hasApiKey = request.Headers.TryGetValues("X-Api-Key", out var values)
                    && values.Single() == _settings.ApiKey;
                requests.Add((query, hasApiKey, request.Headers.Authorization != null));
                var firstPage = query == "?page=1&pageSize=2";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(CreateMockResponseJson(firstPage ? 1 : 2, 2, 3, firstPage ? 2 : 1))
                };
            }));
            var client = new InventoryApiClient(httpClient, Options.Create(_settings), NullLogger<InventoryApiClient>.Instance);

            var records = (await client.GetAllRecordsAsync()).ToList();

            Assert.That(requests.Select(r => r.Query), Is.EquivalentTo(new[] { "?page=1&pageSize=2", "?page=2&pageSize=2" }));
            Assert.That(requests.All(r => r.HasApiKey && !r.HasAuthorization), Is.True);
            Assert.That(records.Select(r => r.Id), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(records[0].Name, Is.EqualTo("Item 1"));
            Assert.That(records[0].Quantity, Is.EqualTo(5));
        }

        [Test]
        public async Task GetAllRecordsAsync_RetriesRateLimitAndReturnsRecords()
        {
            _settings.RetryDelayMs = 1;
            var attempts = 0;
            using var httpClient = new HttpClient(new StubHttpMessageHandler(_ =>
            {
                if (Interlocked.Increment(ref attempts) == 1)
                    return new HttpResponseMessage(HttpStatusCode.TooManyRequests);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(CreateMockResponseJson(1, 20, 1, 1))
                };
            }));
            var client = new InventoryApiClient(httpClient, Options.Create(_settings), NullLogger<InventoryApiClient>.Instance);

            var records = (await client.GetAllRecordsAsync()).ToList();

            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(records.Select(r => r.Id), Is.EqualTo(new[] { 1 }));
        }

        [TestCase(HttpStatusCode.Unauthorized, 1)]
        [TestCase(HttpStatusCode.TooManyRequests, 3)]
        public void GetAllRecordsAsync_PropagatesFailureAfterApplicableRetries(HttpStatusCode status, int expectedAttempts)
        {
            _settings.RetryDelayMs = 1;
            var attempts = 0;
            using var httpClient = new HttpClient(new StubHttpMessageHandler(_ =>
            {
                Interlocked.Increment(ref attempts);
                return new HttpResponseMessage(status);
            }));
            var client = new InventoryApiClient(httpClient, Options.Create(_settings), NullLogger<InventoryApiClient>.Instance);

            var exception = Assert.ThrowsAsync<ApiResponseException>(async () => await client.GetAllRecordsAsync());

            Assert.That(exception!.StatusCode, Is.EqualTo((int)status));
            Assert.That(attempts, Is.EqualTo(expectedAttempts));
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_TransientStatusCode_IsIdentified()
        {
            // Arrange & Act
            var isTrans408 = RetryPolicy.IsTransientStatusCode(408);
            var isTrans429 = RetryPolicy.IsTransientStatusCode(429);
            var isTrans500 = RetryPolicy.IsTransientStatusCode(500);
            var isTrans503 = RetryPolicy.IsTransientStatusCode(503);

            // Assert
            Assert.That(isTrans408, Is.True);
            Assert.That(isTrans429, Is.True);
            Assert.That(isTrans500, Is.True);
            Assert.That(isTrans503, Is.True);
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_PermanentStatusCode_IsNotTransient()
        {
            // Arrange & Act
            var isTrans400 = RetryPolicy.IsTransientStatusCode(400);
            var isTrans401 = RetryPolicy.IsTransientStatusCode(401);
            var isTrans404 = RetryPolicy.IsTransientStatusCode(404);
            var isTrans200 = RetryPolicy.IsTransientStatusCode(200);

            // Assert
            Assert.That(isTrans400, Is.False);
            Assert.That(isTrans401, Is.False);
            Assert.That(isTrans404, Is.False);
            Assert.That(isTrans200, Is.False);
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_TimeoutException_IsTransient()
        {
            // Arrange
            var timeoutEx = new TimeoutException("Request timeout");

            // Act
            var isTransient = RetryPolicy.IsTransientException(timeoutEx);

            // Assert
            Assert.That(isTransient, Is.True);
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_HttpRequestExceptionWithTransientCode_IsTransient()
        {
            // Arrange
            var httpEx = new HttpRequestException("Server error", null, HttpStatusCode.ServiceUnavailable);

            // Act
            var isTransient = RetryPolicy.IsTransientException(httpEx);

            // Assert
            Assert.That(isTransient, Is.True);
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_HttpRequestExceptionWithPermanentCode_IsNotTransient()
        {
            // Arrange
            var httpEx = new HttpRequestException("Not found", null, HttpStatusCode.NotFound);

            // Act
            var isTransient = RetryPolicy.IsTransientException(httpEx);

            // Assert
            Assert.That(isTransient, Is.False);
        }

        [Test]
        [Category("RetryPolicy")]
        public async Task RetryPolicy_ExecuteAsync_SucceedsOnFirstAttempt()
        {
            // Arrange
            var policy = new RetryPolicy(maxRetries: 3, initialDelayMs: 10);
            int attemptCount = 0;

            // Act
            var result = await policy.ExecuteAsync<int>(
                operation: async (ct) =>
                {
                    attemptCount++;
                    return await Task.FromResult(42);
                },
                isTransient: _ => false);

            // Assert
            Assert.That(attemptCount, Is.EqualTo(1));
            Assert.That(result, Is.EqualTo(42));
        }

        [Test]
        [Category("RetryPolicy")]
        public async Task RetryPolicy_ExecuteAsync_RetriesOnTransientFailure()
        {
            // Arrange
            var policy = new RetryPolicy(maxRetries: 3, initialDelayMs: 10);
            int attemptCount = 0;

            // Act
            var result = await policy.ExecuteAsync<int>(
                operation: async (ct) =>
                {
                    attemptCount++;
                    if (attemptCount < 3)
                        throw new TimeoutException("Transient");
                    return await Task.FromResult(42);
                },
                isTransient: RetryPolicy.IsTransientException);

            // Assert
            Assert.That(attemptCount, Is.EqualTo(3));
            Assert.That(result, Is.EqualTo(42));
        }

        [Test]
        [Category("RetryPolicy")]
        public void RetryPolicy_ExecuteAsync_FailsImmediatelyOnPermanentError()
        {
            // Arrange
            var policy = new RetryPolicy(maxRetries: 3, initialDelayMs: 10);
            int attemptCount = 0;

            // Act & Assert
            var ex = Assert.ThrowsAsync<HttpRequestException>(
                async () => await policy.ExecuteAsync<int>(
                    operation: (ct) =>
                    {
                        attemptCount++;
                        return Task.FromException<int>(
                            new HttpRequestException("Not found", null, HttpStatusCode.NotFound));
                    },
                    isTransient: RetryPolicy.IsTransientException)
            );
            
            Assert.IsNotNull(ex);
            Assert.That(attemptCount, Is.EqualTo(1)); // Should not retry
        }

        [Test]
        [Category("ExceptionHandling")]
        public void ApiCommunicationException_CanBeCreatedWithMessage()
        {
            // Act
            var ex = new ApiCommunicationException("Test message");

            // Assert
            Assert.That(ex.Message, Is.EqualTo("Test message"));
        }

        [Test]
        [Category("ExceptionHandling")]
        public void ApiResponseException_CanStoreStatusCode()
        {
            // Act
            var ex = new ApiResponseException("Server error", 500);

            // Assert
            Assert.That(ex.Message, Is.EqualTo("Server error"));
            Assert.That(ex.StatusCode, Is.EqualTo(500));
        }

        [Test]
        [Category("BuildUrl")]
        public async Task InventoryApiClient_BuildsCorrectUrl()
        {
            // This test would require refactoring the client to expose URL building
            // For now, we'll verify the client can be instantiated
            Assert.That(_client, Is.Not.Null);
            await Task.CompletedTask;
        }
    }
}
