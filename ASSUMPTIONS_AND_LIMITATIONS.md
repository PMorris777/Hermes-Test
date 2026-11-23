# Assumptions & Limitations

## Assumptions Made

### 1. **API Endpoint Format**

**Assumption**: The Prolog API endpoint is:
```
GET https://stg.prologmobile.com/api/records?page=1&pageSize=20
```

**What This Means**:
- 1-based page numbering (page 1, 2, 3, ...)
- Query parameters for pagination
- Supports `pageSize` parameter (1-25 range assumed)

**Risk**: If the actual API uses:
- 0-based pagination → Need to adjust
- Different query parameter names → Need to adjust
- Offset/limit instead of page-based → Requires refactoring

**Mitigation**: Verify with API documentation or test with actual endpoint

---

### 2. **API Response Format**

**Assumption**: The API returns JSON with this structure:
```json
{
  "page": 1,
  "pageSize": 20,
  "totalRecords": 157,
  "totalPages": 8,
  "records": [
    {
      "id": "123",
      "name": "Product Name",
      "category": "Electronics",
      "price": 99.99,
      "quantity": 5,
      "lastUpdated": "2026-11-22T10:30:00Z"
    }
  ]
}
```

**What This Means**:
- Exact field names and types as modeled
- ISO 8601 date format for `lastUpdated`
- All fields are required (no nulls)

**Risk**: If the API uses:
- Different field names → Deserialization will fail
- Different date formats → Parsing will fail
- Optional/nullable fields → Type mismatches

**Mitigation**: 
- Run integration test against actual API
- Add defensive JSON parsing if needed
- Handle optional fields with nullable types

---

### 3. **Authentication Method**

**Assumption**: API uses Bearer token authentication:
```http
Authorization: Bearer {ApiKey}
```

**What This Means**:
- API key is a simple string token
- No OAuth2 or complex flow needed
- Token doesn't expire during a single request

**Risk**: If the API uses:
- API Key header format → Different header name
- OAuth2 → Need token exchange
- Mutual TLS → Need certificates

**Mitigation**: Adjust `InventoryApiClient.FetchPageAsync()` authorization logic

---

### 4. **Retry Transient Errors**

**Assumption**: These HTTP status codes are transient and should be retried:
- `408` Request Timeout
- `429` Too Many Requests (rate limit)
- `500` Internal Server Error
- `503` Service Unavailable

**What This Means**:
- Same request may succeed on retry
- Safe to retry without side effects (GET is idempotent)
- Waiting and retrying is beneficial

**Risk**: If the API:
- Returns `429` permanently (not rate-limited)
- Returns `500` for permanent errors (not transient)
- Has side effects on retry

**Mitigation**: Monitor production logs for retry patterns

---

### 5. **Category and Record Data Quality**

**Assumption**: The data from the API is:
- **Category names**: Non-empty strings, unique per category
- **Record IDs**: Unique within dataset
- **Prices**: Positive numbers
- **Quantities**: Non-negative integers
- **Dates**: Valid ISO 8601 format

**What This Means**:
- No data validation needed beyond type conversion
- No duplicate ID detection needed
- No empty category strings

**Risk**: If the API provides:
- Duplicate IDs → May aggregate incorrectly
- Negative prices → Totals will be wrong
- Empty categories → Unknown behavior
- Malformed dates → Parsing will fail

**Mitigation**: 
- Add defensive validation if data quality is unknown
- Document known data quality issues
- Alert on anomalies in production

---

### 6. **Quantity > 0 Filter**

**Assumption**: Only items with `Quantity > 0` are considered available/sellable.

**What This Means**:
- Zero-quantity items are excluded from aggregation
- Aggregation totals don't include zero-quantity items

**Risk**: If the business logic is:
- Include zero-quantity items for valuation purposes
- Filter on a different field
- Complex quantity logic (reserved, allocated, etc.)

**Mitigation**: Modify `InventoryAggregationService.AggregateRecords()` filter

---

### 7. **Most Recent = Max Last Updated**

**Assumption**: "Most recently updated" means the record with the latest `lastUpdated` timestamp.

**What This Means**:
- Simple ISO 8601 string comparison works (lexicographic ordering)
- No special timezone handling needed
- No tie-breaking logic needed

**Risk**: If:
- Tie-breaking is needed (multiple records with same timestamp)
- Timezone conversion is required
- "Most recent" means something different

**Mitigation**: Enhance `FindMostRecentlyUpdated()` logic if needed

---

### 8. **No Data Persistence Required**

**Assumption**: Results are computed on-demand and not stored.

**What This Means**:
- Each request fetches fresh data from Prolog API
- No caching layer
- No database storage needed

**Risk**: If requirements change to:
- Cache results for performance
- Store historical aggregations
- Support offline mode

**Mitigation**: Add caching or persistence layer later

---

### 9. **Single Page Response**

**Assumption**: The aggregated result fits in a single HTTP response.

**What This Means**:
- All categories returned in one JSON payload
- No pagination of results needed
- 157 records (~50-100KB JSON) is acceptable response size

**Risk**: If:
- Number of categories grows very large
- Response size becomes a problem
- Clients need pagination of results

**Mitigation**: Implement result pagination in controller if needed

---

### 10. **Synchronous Request/Response Pattern**

**Assumption**: Clients expect synchronous GET requests → immediate response.

**What This Means**:
- Request waits for all data to be fetched and aggregated
- No background job/queue pattern
- Timeout is 30 seconds (default configured)

**Risk**: If:
- API is very slow (> 30 seconds for 157 records)
- Timeout is insufficient
- Real-time is not required (async processing could work)

**Mitigation**: 
- Increase timeout in `appsettings.json`
- Implement async processing/webhooks if needed

---

## Limitations

### 1. **No Caching**

**Current**: Every request fetches all data from Prolog API.

**Limitation**: 
- Performance degrades if endpoint is called frequently
- Unnecessary API load

**When This Becomes a Problem**:
- High traffic (> 10 requests/second)
- API rate limits reached
- Stale data acceptable (e.g., 1-hour old)

**Future Enhancement**:
```csharp
// Cache aggregation results for 1 hour
builder.Services.AddMemoryCache();
```

---

### 2. **No Data Validation**

**Current**: Assumes API provides clean, correctly formatted data.

**Limitation**:
- Malformed data causes exceptions
- No defensive programming
- No business rule validation

**When This Becomes a Problem**:
- API begins returning unexpected formats
- Data quality degrades
- Business rules change

**Future Enhancement**:
```csharp
// Add validation layer
if (record.Price < 0 || record.Quantity < 0)
    throw new InvalidDataException();
```

---

### 3. **No Duplicate ID Detection**

**Current**: Assumes all record IDs are unique.

**Limitation**:
- Duplicate IDs silently aggregate (may cause incorrect totals)
- No alerting mechanism

**When This Becomes a Problem**:
- API provides duplicate data
- Data corruption occurs
- Audit trail is needed

**Future Enhancement**:
```csharp
var duplicates = records.GroupBy(r => r.Id)
    .Where(g => g.Count() > 1)
    .Select(g => g.Key);
if (duplicates.Any())
    _logger.LogWarning("Duplicate IDs found: {Ids}", string.Join(",", duplicates));
```

---

### 4. **Sequential Page 1 Requirement**

**Current**: First page must be fetched sequentially to determine total pages.

**Limitation**:
- Cannot start parallel processing immediately
- If first page is very large (20+ items), initial latency

**When This Becomes a Problem**:
- API changes pagination approach
- TotalPages is not provided in response
- Very large page size needed

**Current Design**:
```
Sequential: Page 1 (1s) ──→ Parallel: Pages 2-8 (1s)
Total: ~2 seconds
```

**Alternative if TotalPages always known**:
```
Parallel: Pages 1-8 immediately
Total: ~1 second (but risky)
```

---

### 5. **No Error Recovery Strategies**

**Current**: Errors are either retried (transient) or immediately failed.

**Limitation**:
- No fallback data (e.g., last-known-good aggregation)
- No circuit breaker (if API is permanently down)
- No graceful degradation

**When This Becomes a Problem**:
- Prolog API down for extended period
- Clients need "best effort" responses
- SLA requires 99.9% uptime

**Future Enhancement**:
```csharp
// Cache last successful result
// Return stale data if API fails
// Add circuit breaker (don't retry if failing > N times)
```

---

### 6. **Hardcoded PageSize**

**Current**: `PageSize` is 20 (configured, not user-controllable).

**Limitation**:
- API caller cannot request different page sizes
- Must adjust configuration to change pagination strategy

**When This Becomes a Problem**:
- Large payloads cause timeouts
- Need fine-grained pagination control
- Different clients need different page sizes

**Future Enhancement**:
```csharp
[HttpGet("aggregated")]
public async Task<IActionResult> GetAggregatedInventory(
    [FromQuery] int pageSize = 20)
{
    // Use user-provided pageSize
}
```

---

### 7. **No Compression**

**Current**: JSON responses are not compressed.

**Limitation**:
- Large responses consume more bandwidth
- Slower over slow connections

**When This Becomes a Problem**:
- Clients on slow networks
- High volume of requests
- Mobile clients with limited bandwidth

**Current Mitigation**: Kestrel/reverse proxy can enable gzip automatically

---

### 8. **No OpenAPI/Swagger Schema Documentation**

**Current**: Endpoint exists but OpenAPI schema might be incomplete.

**Limitation**:
- API consumers lack detailed documentation
- IDE autocomplete not available for clients
- Testing tools (Postman) need manual setup

**Future Enhancement**:
```csharp
/// <summary>Gets aggregated inventory grouped by category</summary>
/// <returns>Aggregated inventory data</returns>
[HttpGet("aggregated")]
[ProduceResponseType(typeof(ResponseEnvelope<AggregationResult>), 200)]
[ProduceResponseType(typeof(ResponseEnvelope<object>), 502)]
[ProduceResponseType(typeof(ResponseEnvelope<object>), 503)]
public async Task<IActionResult> GetAggregatedInventory()
```

---

### 9. **No Request Tracing / Correlation IDs**

**Current**: Each request is logged independently.

**Limitation**:
- Difficult to trace a single request through logs
- Cross-cutting concerns not easily identifiable
- Distributed tracing not supported

**When This Becomes a Problem**:
- Multi-service deployment
- Debugging complex issues
- Performance analysis across services

**Future Enhancement**:
```csharp
// Add correlation ID to request context
var correlationId = Guid.NewGuid();
// Log it in every statement
_logger.LogInformation("Request {CorrelationId} started", correlationId);
```

---

### 10. **No Health Checks**

**Current**: No `/health` endpoint to monitor service status.

**Limitation**:
- Load balancers can't detect service failure
- Kubernetes orchestration lacks health probes
- No early warning of issues

**Future Enhancement**:
```csharp
builder.Services.AddHealthChecks()
    .AddUrlGroup(new Uri("https://stg.prologmobile.com/api/records?page=1"), "prolog-api");
app.MapHealthChecks("/health");
```

---

### 11. **No Rate Limiting**

**Current**: No protection against abuse or accidental DoS.

**Limitation**:
- Unbounded requests to Prolog API
- Potential for cascading failures
- No protection against malicious clients

**When This Becomes a Problem**:
- High traffic suddenly spikes
- Prolog API quota exceeded
- Need to protect service from abuse

**Future Enhancement**:
```csharp
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("fixed", window =>
    {
        window.PermitLimit = 100;
        window.Window = TimeSpan.FromSeconds(60);
    });
});
```

---

### 12. **No Integration Tests in Automated Pipeline**

**Current**: Manual testing against actual API.

**Limitation**:
- CI/CD pipeline cannot verify integration
- Real API changes discovered in production
- No regression detection

**When This Becomes a Problem**:
- Prolog API changes format
- Changes are deployed without testing
- Bugs caught by customers first

**Future Enhancement**:
```bash
# Add integration test stage to CI/CD
# Use test/staging API endpoint
# Run before production deployment
```

---

## Known Workarounds

### 1. **Port Already in Use**
```bash
netstat -ano | findstr :5000
taskkill /PID <PID> /F
```

### 2. **User Secrets Not Loading**
```bash
dotnet user-secrets clear
dotnet user-secrets init
dotnet user-secrets set "InventoryApi:ApiKey" "..."
```

### 3. **401 Unauthorized from Prolog API**
- Verify API key is correct
- Check staging environment is accessible
- Confirm Bearer header format

### 4. **Timeout on Slow Network**
- Increase `TimeoutSeconds` in appsettings.json
- Increase from 30 to 60+ seconds

---

## Future Roadmap

### Phase 2 (Near-term)
- [ ] Add health checks endpoint
- [ ] Implement caching (in-memory or Redis)
- [ ] Add OpenAPI schema improvements
- [ ] Implement correlation IDs for tracing

### Phase 3 (Medium-term)
- [ ] Add data validation layer
- [ ] Circuit breaker pattern
- [ ] Fallback/cache mechanisms
- [ ] Request/response compression

### Phase 4 (Long-term)
- [ ] Database persistence
- [ ] Rate limiting
- [ ] Distributed tracing (OpenTelemetry)
- [ ] Kubernetes deployment
- [ ] GraphQL endpoint (alternative to REST)

---

**Last Updated**: 2026-11-22

**Review Frequency**: Quarterly or after major API changes
