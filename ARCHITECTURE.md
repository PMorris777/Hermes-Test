# Architecture Documentation

## System Overview

```
┌─────────────────────────────────────────────────────────────────────┐
│                        HTTP Client / Browser                        │
└─────────────────────────────────────────────────────────────────────┘
                                  │
                        GET /api/inventory/aggregated
                                  │
                                  ▼
┌─────────────────────────────────────────────────────────────────────┐
│                      Kestrel Web Server (ASP.NET Core)              │
│                                                                     │
│  ┌────────────────────────────────────────────────────────────┐   │
│  │ InventoryController.GetAggregatedInventory()              │   │
│  │  - Receives HTTP request                                 │   │
│  │  - Coordinates the workflow                              │   │
│  │  - Handles errors and returns appropriate HTTP responses │   │
│  └──────────────────┬─────────────────────────────────────────┘   │
│                     │                                               │
│                     ├──────────────────────────────────┐            │
│                     │                                  │            │
│                     ▼                                  ▼            │
│  ┌────────────────────────────────┐  ┌──────────────────────────┐ │
│  │ InventoryAggregationService    │  │ IInventoryApiClient      │ │
│  │                                │  │ (InventoryApiClient)     │ │
│  │ - GroupBy Category             │  │                          │ │
│  │ - Calculate Totals             │  │ - Pagination Handling    │ │
│  │ - Find Most Recent             │  │ - Retry Logic            │ │
│  │ - Filter (qty > 0)             │  │ - Bearer Token Auth      │ │
│  │                                │  │ - Error Classification   │ │
│  │ PURE BUSINESS LOGIC            │  │                          │ │
│  │ (No dependencies on HTTP)      │  │ COMMUNICATION LAYER      │ │
│  └────────────────────────────────┘  │ (Knows about HTTP only)  │
│                                       └─────────────┬────────────┘
│                                                     │
│  ┌────────────────────────────────────────────────┘
│  │
│  ├─ Logs via ILogger<T>  (Structured Logging)
│  │
│  └─ Configuration via IOptions<InventoryApiSettings>
│      (DI Container provides merged settings)
│
└─────────────────────────────────────────────────────────────────────┘
                                  │
                        (via HttpClientFactory)
                                  │
                                  ▼
                    ┌──────────────────────────┐
                    │   Prolog Mobile API      │
                    │  stg.prologmobile.com   │
                    │                          │
                    │ GET /api/records         │
                    │   ?page=N                │
                    │   &pageSize=20           │
                    │                          │
                    │ Authorization: Bearer    │
                    │   {ApiKey}               │
                    └──────────────────────────┘
```

---

## Component Architecture

### 1. **InventoryController** (HTTP Layer)

**Location**: `Controllers/InventoryController.cs`

**Responsibility**: 
- Accept HTTP requests
- Coordinate service calls
- Handle errors and return appropriate HTTP responses
- Provide logging context

**Key Methods**:
```csharp
[HttpGet("aggregated")]
public async Task<IActionResult> GetAggregatedInventory()
```

**Flow**:
1. Calls `IInventoryApiClient.GetAllRecordsAsync()` to fetch records
2. Passes results to `InventoryAggregationService.AggregateRecords()`
3. Wraps response in `ResponseEnvelope<T>`
4. Returns appropriate HTTP status code and JSON

**Error Handling**:
- `ApiCommunicationException` → 503 Service Unavailable
- `ApiResponseException` → 502 Bad Gateway
- Generic `Exception` → 500 Internal Server Error

---

### 2. **InventoryApiClient** (Data Access / Communication Layer)

**Location**: `Services/InventoryApiClient.cs`

**Interface**: `IInventoryApiClient`

**Responsibility**:
- Fetch paginated records from Prolog API
- Handle pagination internally (caller doesn't see pages)
- Implement retry logic
- Classify errors and throw appropriate exceptions
- Manage HTTP requests and responses

**Key Methods**:
```csharp
public async Task<IEnumerable<Record>> GetAllRecordsAsync(CancellationToken cancellationToken = default)
```

**Features**:
- **Pagination Strategy**:
  - Fetch page 1 sequentially to get total page count
  - Fetch remaining pages in parallel with `Task.WhenAll`
  - Yield/return results as `IEnumerable<Record>`

- **Retry Logic** (Hand-written):
  - 3 maximum attempts
  - Exponential backoff: 1s, 2s, 4s
  - Transient errors (408, 429, 500, 503): Retry
  - Permanent errors (400, 401, 403, 404): Fail immediately

- **Authentication**:
  - Adds `Authorization: Bearer {ApiKey}` header
  - ApiKey from `IOptions<InventoryApiSettings>`

- **HTTP Client Management**:
  - Uses `HttpClient` from dependency injection (IHttpClientFactory)
  - Reuses connections (no per-request creation)
  - Implements proper async/await throughout

**Error Classification**:
```csharp
// Network/connectivity issues
throw new ApiCommunicationException("...", ex);

// Invalid response/parsing errors
throw new ApiResponseException("...", statusCode);
```

---

### 3. **InventoryAggregationService** (Business Logic Layer)

**Location**: `Services/InventoryAggregationService.cs`

**Responsibility**:
- Pure business logic for aggregating records
- Group by category
- Calculate totals and counts
- Find most recently updated item
- Filter out zero-quantity items

**Key Methods**:
```csharp
public List<CategoryAggregate> AggregateRecords(IEnumerable<Record> records)
```

**Features**:
- **Pure Function**: No HTTP, no side effects
- **Filter**: Only records with `Quantity > 0`
- **Group**: By `Category`
- **Calculate**:
  - `TotalInventoryValue = Sum(Price × Quantity)`
  - `AvailableRecordCount = Count()`
  - `MostRecentlyUpdated = Max(LastUpdated)`
- **Sort**: Results by category name

**Why Pure Function**:
- Fully testable without mocking
- Reusable in other contexts
- Easy to understand and modify

---

### 4. **RetryPolicy** (Resilience)

**Location**: `Services/RetryPolicy.cs`

**Responsibility**:
- Hand-written retry mechanism
- Exponential backoff
- Determine if error is transient

**Key Methods**:
```csharp
public async Task<T> ExecuteAsync<T>(
    Func<CancellationToken, Task<T>> operation,
    Func<Exception, bool> isTransient,
    CancellationToken cancellationToken)
```

**Algorithm**:
1. Attempt operation
2. If fails, check if error is transient
3. If transient and retries remaining:
   - Wait (exponential backoff)
   - Retry
4. If permanent or max retries exceeded:
   - Throw exception

**Backoff Calculation**:
```
Attempt 1: Fail
Wait 1 second
Attempt 2: Fail
Wait 2 seconds
Attempt 3: Fail
Wait 4 seconds
Attempt 4: Fail → Give up
```

---

### 5. **Models & DTOs**

#### **Record.cs**
```csharp
public class Record
{
    public string Id { get; set; }
    public string Name { get; set; }
    public string Category { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public string LastUpdated { get; set; }  // ISO 8601 string
}
```
- From Prolog API
- Represents a single inventory item

#### **ApiResponse.cs**
```csharp
public class ApiResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
    public List<Record> Records { get; set; }
}
```
- Prolog API pagination response format

#### **CategoryAggregate.cs**
```csharp
public class CategoryAggregate
{
    public string Category { get; set; }
    public decimal TotalInventoryValue { get; set; }
    public int AvailableRecordCount { get; set; }
    public MostRecentlyUpdated? MostRecentlyUpdated { get; set; }
}
```
- Our aggregated result for one category

#### **ResponseEnvelope<T>.cs**
```csharp
public class ResponseEnvelope<T>
{
    public T? Data { get; set; }
    public string? Error { get; set; }
}
```
- Generic wrapper for all HTTP responses
- Success: `{ data: {...}, error: null }`
- Error: `{ data: null, error: "message" }`

---

### 6. **Custom Exceptions**

**Location**: `Services/ApiExceptions.cs`

```csharp
public class InventoryApiException : Exception { }

public class ApiCommunicationException : InventoryApiException
{
    // Network/connectivity failures
    // Transient - can be retried
}

public class ApiResponseException : InventoryApiException
{
    public int? StatusCode { get; set; }
    // Invalid response/parsing errors
    // Permanent or transient depending on status code
}
```

**Error Classification**:
- `ApiCommunicationException`: Network issues, timeouts → retry
- `ApiResponseException(400, 401, 403, 404)`: Bad request → don't retry
- `ApiResponseException(500, 503)`: Server errors → retry

---

## Dependency Injection (DI) Container

**Location**: `Program.cs`

**Setup**:
```csharp
// Register HttpClient with factory
builder.Services.AddHttpClient<IInventoryApiClient, InventoryApiClient>();

// Register business logic service
builder.Services.AddScoped<InventoryAggregationService>();

// Register controllers (ASP.NET Core standard)
builder.Services.AddControllers();
```

**What This Provides**:
- `HttpClient` → Injected into `InventoryApiClient`
- `IOptions<InventoryApiSettings>` → Configuration
- `ILogger<T>` → Logging
- Controllers have dependencies automatically injected

**Configuration Loading**:
```csharp
builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddUserSecrets<Program>(optional: true);
```

**Order of precedence**:
1. `appsettings.json` (defaults, non-sensitive)
2. `appsettings.{Environment}.json` (if exists)
3. User Secrets (overwrites above)
4. Environment Variables (overwrites all)

---

## Data Flow

### Request: GET /api/inventory/aggregated

```
1. HTTP Request arrives
   ↓
2. InventoryController.GetAggregatedInventory() called
   ├─ Logs: "Received request for aggregated inventory"
   │
   ├─ Calls: IInventoryApiClient.GetAllRecordsAsync()
   │   │
   │   ├─ Logs: "Starting fetch of all inventory records"
   │   │
   │   ├─ Calls: FetchPageWithRetryAsync(page=1)
   │   │   │
   │   │   ├─ Calls: FetchPageAsync(page=1)
   │   │   │   ├─ Builds URL with query params
   │   │   │   ├─ Adds Authorization header (Bearer token)
   │   │   │   ├─ Calls: _httpClient.SendAsync()
   │   │   │   ├─ Deserializes JSON response
   │   │   │   └─ Returns ApiResponse
   │   │   │
   │   │   └─ If error:
   │   │       ├─ Check if transient
   │   │       ├─ If yes → Wait (backoff) and retry
   │   │       └─ If no → Throw exception
   │   │
   │   ├─ Gets TotalPages from first response
   │   │
   │   ├─ Creates tasks for pages 2..N
   │   │
   │   ├─ Awaits: Task.WhenAll(pageTasks)
   │   │   └─ Fetches all remaining pages in parallel
   │   │
   │   └─ Yields all records
   │
   ├─ Calls: InventoryAggregationService.AggregateRecords(records)
   │   │
   │   ├─ Filters: quantity > 0
   │   ├─ Groups: by category
   │   ├─ Calculates: totals, counts, most recent
   │   └─ Returns: List<CategoryAggregate>
   │
   ├─ Wraps: ResponseEnvelope<AggregationResult>.Success(result)
   │
   └─ Returns: 200 OK + JSON response
      
   ✅ SUCCESS: { "data": { "categories": [...] }, "error": null }
```

### Error Flow

```
1. If ApiCommunicationException (network/timeout):
   ├─ Logs: Error with exception details
   └─ Returns: 503 Service Unavailable
      { "data": null, "error": "Service unavailable: ..." }

2. If ApiResponseException (bad response):
   ├─ Logs: Error with status code
   └─ Returns: 502 Bad Gateway
      { "data": null, "error": "Bad gateway: ..." }

3. If unexpected Exception:
   ├─ Logs: Error with full stack trace
   └─ Returns: 500 Internal Server Error
      { "data": null, "error": "Internal server error" }
```

---

## Configuration & Secrets

### Configuration Hierarchy

```
appsettings.json
├─ BaseUrl: https://stg.prologmobile.com
├─ ApiKey: "" (EMPTY)
├─ MaxRetries: 3
├─ RetryDelayMs: 1000
├─ TimeoutSeconds: 30
└─ PageSize: 20

User Secrets (overwrites ApiKey above)
└─ InventoryApi:ApiKey: 20a5b2bc-7925-43ce-a582-e61d8829ad87

Environment Variables (overwrites all, for CI/CD)
└─ InventoryApi__ApiKey: <production-key>

Result at Runtime:
{
  "BaseUrl": "https://stg.prologmobile.com",
  "ApiKey": "20a5b2bc-7925-43ce-a582-e61d8829ad87",  // From secrets
  "MaxRetries": 3,
  "RetryDelayMs": 1000,
  "TimeoutSeconds": 30,
  "PageSize": 20
}
```

---

## Logging Strategy

### Structured Logging with ILogger<T>

```csharp
// Information: Normal operations
_logger.LogInformation("Starting fetch of all inventory records");

// Debug: Detailed flow information
_logger.LogDebug("Requesting page {PageNumber} from {Url}", pageNumber, url);

// Warning: Potential issues but recoverable
_logger.LogWarning(ex, "HTTP request exception for page {PageNumber}", pageNumber);

// Error: Failures that need attention
_logger.LogError(ex, "API returned status {StatusCode}", statusCode);
```

**Console Output (Development)**:
```
info: HermesTest.Controllers.InventoryController[0]
      Received request for aggregated inventory
info: HermesTest.Services.InventoryApiClient[0]
      Starting fetch of all inventory records
info: System.Net.Http.HttpClient.IInventoryApiClient.LogicalHandler[100]
      Start processing HTTP request GET https://stg.prologmobile.com/api/records?page=1&pageSize=20
info: System.Net.Http.HttpClient.IInventoryApiClient.ClientHandler[101]
      Received HTTP response headers after 471.084ms - 200
```

---

## Testing Strategy

### Unit Tests

**InventoryAggregationServiceTests**:
- No external dependencies
- Test with known datasets
- Verify grouping, filtering, calculations
- Fast and deterministic

**InventoryApiClientTests**:
- Mock HTTP responses
- Test pagination logic
- Test retry behavior
- Test error classification

### Integration Tests

**Manual Testing**:
1. Start application: `dotnet run`
2. Use Swagger UI: http://localhost:5000/swagger
3. Call endpoint: GET /api/inventory/aggregated
4. Verify response format and data

---

## Performance Considerations

### Connection Pooling
- HttpClientFactory manages connection reuse
- Each request doesn't create a new TCP connection
- Reduces latency and resource usage

### Pagination Parallelism
```
Page 1: Fetched sequentially
        ↓ (need total page count)
Pages 2-N: Fetched in parallel with Task.WhenAll
           Significantly faster than sequential fetch
```

**Example**: 8 pages
- Sequential: ~8 seconds (if 1s per page)
- Parallel: ~2 seconds (1s for page 1 + 1s for pages 2-8 in parallel)

### Memory Efficiency
- `IEnumerable<Record>` for lazy evaluation
- Aggregation materializes only final results
- Not loading all records into memory at once

---

## Security Architecture

### API Key Protection

```
❌ NOT in source code
❌ NOT in appsettings.json
✅ User Secrets (local machine, ~/.microsoft/usersecrets/...)
✅ Environment Variables (CI/CD pipelines)
✅ Azure Key Vault (production)
```

### HTTP Security

```
✅ Bearer Token Authorization
✅ HTTPS enforcement (UseHttpsRedirection middleware)
✅ No sensitive data in logs
✅ No exception stack traces in HTTP responses
```

### Dependency Security

```
✅ HttpClientFactory prevents connection leaks
✅ Proper async/await (no blocking calls)
✅ CancellationToken support (avoid hanging requests)
✅ Timeout enforcement (30 seconds default)
```

---

## Deployment Architecture

### Local Development
```
dotnet run → Kestrel (http://localhost:5000)
            → Logs to console
            → Uses user secrets
```

### Production Deployment
```
Docker Container / VM
├─ Kestrel server
├─ Environment variables for secrets
└─ Behind reverse proxy (nginx/Azure AppGateway)
   ├─ HTTPS termination
   ├─ Load balancing
   └─ Rate limiting
```

---

## Decision Rationale

| Decision | Rationale |
|----------|-----------|
| Layered Architecture | Separation of concerns, testability, reusability |
| Pure Aggregation Service | No dependencies on HTTP layer, fully testable |
| Hand-written Retry | Full control, educational, no external dependencies |
| Sequential Page 1 + Parallel Rest | Efficient pagination respecting API rate limits |
| Bearer Token Auth | Standard REST API authentication pattern |
| User Secrets | Secure local development, no source control leaks |
| HttpClientFactory | Connection pooling, resource efficiency |
| Structured Logging | Debugging, monitoring, production insights |

---

**Last Updated**: 2026-11-22
