# Testing Guide

## Running the Application

### Start the Server

```bash
cd "Hermes Test"
dotnet run --configuration Debug
```

**Output**:
```
info: Microsoft.AspNetCore.Hosting.Diagnostics[1]
      Application started. Press Ctrl+C to stop, Ctrl+Break for harder stop, SIGTERM (Ctrl+C) or SIGKILL (Ctrl+Break) to force stop.
info: Microsoft.AspNetCore.Hosting.Diagnostics[2]
      Hosting environment: Development
      Content root path: C:\Users\pmorr\OneDrive\Desktop\Hermes Test
      Now listening on: http://localhost:5000
      Now listening on: https://localhost:5001
```

---

## Testing Endpoints

### Method 1: Swagger UI

1. Start the application
2. Open: http://localhost:5000/swagger
3. Click on **GET /api/inventory/aggregated**
4. Click **Try it out**
5. Click **Execute**
6. View response below

**Expected Response (200 OK)**:
```json
{
  "data": {
    "categories": [
      {
        "category": "Electronics",
        "totalInventoryValue": 15000.50,
        "availableRecordCount": 5,
        "mostRecentlyUpdated": {
          "recordId": "12345",
          "name": "Laptop",
          "lastUpdated": "2026-11-22T15:30:00Z"
        }
      }
    ]
  },
  "error": null
}
```

---

### Method 2: curl

```bash
# Simple request
curl -X GET http://localhost:5000/api/inventory/aggregated

# With verbose output
curl -v http://localhost:5000/api/inventory/aggregated

# Pretty print JSON response
curl -s http://localhost:5000/api/inventory/aggregated | python -m json.tool

# Save response to file
curl -s http://localhost:5000/api/inventory/aggregated > response.json
```

---

### Method 3: PowerShell

```powershell
# Simple request
(Invoke-WebRequest -Uri "http://localhost:5000/api/inventory/aggregated" -Method Get).Content | ConvertFrom-Json

# Full response with headers
$response = Invoke-WebRequest -Uri "http://localhost:5000/api/inventory/aggregated" -Method Get
$response | Select-Object StatusCode, Headers
$response.Content | ConvertFrom-Json | ConvertTo-Json -Depth 10
```

---

### Method 4: Postman / Insomnia

1. Create new request
2. Method: `GET`
3. URL: `http://localhost:5000/api/inventory/aggregated`
4. Click Send
5. View response in body panel

---

## Unit Tests

### Run All Tests

```bash
dotnet test
```

**Output**:
```
Test run for C:\Users\pmorr\OneDrive\Desktop\Hermes Test\HermesTest.Tests\HermesTest.Tests.csproj
Run Settings: Default Run Settings
Test Executor: VSTest Adapter v2.6.5+g6a3ba0f1f4

InventoryAggregationServiceTests
  ✓ AggregateRecords_EmptyInput_ReturnsEmptyList
  ✓ AggregateRecords_SingleRecord_ReturnsSingleCategory
  ✓ AggregateRecords_MultipleRecords_GroupsByCategory
  ✓ AggregateRecords_FilterZeroQuantity_ExcludesZeroItems
  ✓ AggregateRecords_CalculatesTotals_CorrectSum
  ✓ AggregateRecords_FindsMostRecent_CorrectRecord

InventoryApiClientTests
  ✓ GetAllRecordsAsync_SuccessfulPagination_ReturnsAllRecords
  ✓ GetAllRecordsAsync_TransientFailure_RetriesAndSucceeds
  ✓ GetAllRecordsAsync_PermanentFailure_ThrowsException
  ✓ GetAllRecordsAsync_Timeout_ThrowsCommunicationException

Passed!  12 tests in 1.2s
```

### Run Specific Test Class

```bash
dotnet test --filter "FullyQualifiedName~InventoryAggregationServiceTests"
```

### Run with Verbose Output

```bash
dotnet test --verbosity detailed
```

### Generate Coverage Report

```bash
dotnet test /p:CollectCoverage=true /p:CoverageFormat=cobertura
```

---

## Integration Testing

### Test Scenario 1: Successful Request

**Setup**:
1. Start application: `dotnet run`
2. API key is configured in user secrets

**Test**:
```bash
curl http://localhost:5000/api/inventory/aggregated
```

**Expected**:
- Status: 200 OK
- Response body contains `categories` array
- `error` is `null`

**Logs Should Show**:
```
info: HermesTest.Controllers.InventoryController[0]
      Received request for aggregated inventory
info: HermesTest.Services.InventoryApiClient[0]
      Starting fetch of all inventory records
info: HermesTest.Services.InventoryAggregationService[0]
      Successfully aggregated {CategoryCount} categories
```

---

### Test Scenario 2: 401 Unauthorized

**Setup**:
1. Remove or invalidate API key in user secrets
2. Start application

**Test**:
```bash
curl http://localhost:5000/api/inventory/aggregated
```

**Expected**:
- Status: 502 Bad Gateway
- Response body:
  ```json
  {
    "data": null,
    "error": "Bad gateway: Invalid response from the inventory service"
  }
  ```

**Logs Should Show**:
```
fail: HermesTest.Services.InventoryApiClient[0]
      API returned status Unauthorized for page 1
fail: HermesTest.Controllers.InventoryController[0]
      API returned invalid response (Status: 401)
      HermesTest.Services.ApiResponseException: API returned status 401 Unauthorized
```

---

### Test Scenario 3: Network Timeout

**Setup**:
1. Configure invalid API endpoint (unreachable)
2. Start application

**Test**:
```bash
curl --max-time 35 http://localhost:5000/api/inventory/aggregated
```

**Expected**:
- Status: 503 Service Unavailable (after 30+ second timeout)
- Response body:
  ```json
  {
    "data": null,
    "error": "Service unavailable: Unable to reach the inventory service"
  }
  ```

**Logs Should Show**:
```
fail: HermesTest.Services.InventoryApiClient[0]
      Unexpected error fetching records from API
      System.Net.Http.HttpRequestException: Unable to connect...
```

---

## Performance Testing

### Load Test (Low Volume)

```bash
# 10 sequential requests
for i in {1..10}; do
  curl -s -w "Request $i: %{http_code}\n" \
    http://localhost:5000/api/inventory/aggregated
done
```

### Load Test (Parallel)

```bash
# 5 parallel requests
for i in {1..5}; do
  curl -s http://localhost:5000/api/inventory/aggregated &
done
wait
```

### Measure Response Time

```bash
# Using curl
curl -s -w "Total time: %{time_total}s\n" \
  -o /dev/null \
  http://localhost:5000/api/inventory/aggregated

# Using PowerShell
$start = Get-Date
$response = Invoke-WebRequest http://localhost:5000/api/inventory/aggregated
$duration = (Get-Date) - $start
Write-Host "Response time: $($duration.TotalSeconds) seconds"
```

**Expected Performance**:
- Healthy API: 500ms - 1500ms
- With retries: 2000ms - 5000ms (depending on backoff)

---

## Stress Testing

### High Concurrency

```bash
# Using Apache Bench (if installed)
ab -n 100 -c 10 http://localhost:5000/api/inventory/aggregated

# Using hey (alternative)
# Install: go install github.com/rakyll/hey@latest
hey -n 100 -c 10 http://localhost:5000/api/inventory/aggregated
```

**Metrics to Monitor**:
- Average response time
- Max response time
- Errors/failures
- Throughput (requests/sec)

---

## Monitoring & Logs

### View Real-time Logs

The application logs to console when running:

```bash
dotnet run 2>&1 | tee app.log
```

**Log Levels**:
- `info`: Normal operations
- `warn`: Potential issues
- `error`: Failures
- `debug`: Detailed flow (use `--configuration Debug`)

### Filter Logs by Component

```bash
# Only API client logs
dotnet run 2>&1 | grep "InventoryApiClient"

# Only errors
dotnet run 2>&1 | grep "fail:"

# Specific request (if correlation ID implemented)
dotnet run 2>&1 | grep "RequestId=abc123"
```

---

## Debugging

### Enable Debug Logging

**In appsettings.json**:
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Debug",
      "HermesTest": "Debug"
    }
  }
}
```

### VS Code Debugging

1. Press `F5` to start with debugger
2. Set breakpoints in code
3. Request endpoint: `curl http://localhost:5000/api/inventory/aggregated`
4. Debugger pauses at breakpoints
5. Inspect variables in Debug Console

**Breakpoint Locations**:
- `InventoryController.GetAggregatedInventory()` - line 36
- `InventoryApiClient.FetchPageAsync()` - line 123
- `InventoryAggregationService.AggregateRecords()` - line 15

---

## Common Test Cases

### Test Case 1: Empty Data
```bash
# Mock API to return 0 records
# Verify: Empty categories array returned
curl http://localhost:5000/api/inventory/aggregated
# Expect: { "data": { "categories": [] }, "error": null }
```

### Test Case 2: Single Category
```bash
# Mock API to return only "Electronics" items
# Verify: One category in response
curl http://localhost:5000/api/inventory/aggregated
# Expect: 1 item in categories array
```

### Test Case 3: Multiple Categories
```bash
# Mock API to return mixed categories
# Verify: All categories present and totals correct
curl http://localhost:5000/api/inventory/aggregated
# Expect: 3+ categories with correct totals
```

### Test Case 4: Zero Quantity Items
```bash
# Mock API to return items with quantity=0
# Verify: Zero-quantity items excluded
curl http://localhost:5000/api/inventory/aggregated
# Expect: Only positive-quantity items in result
```

### Test Case 5: Large Dataset
```bash
# Mock API to return 1000+ items
# Verify: Performance and memory usage acceptable
curl -w "Time: %{time_total}s\n" \
  http://localhost:5000/api/inventory/aggregated
# Expect: Response in < 5 seconds
```

---

## Error Scenarios

### Scenario 1: API Returns 400 Bad Request

**Expected Behavior**:
- Status: 502 Bad Gateway
- Error message: "Bad gateway: Invalid response from the inventory service"
- No retry (400 is permanent error)

### Scenario 2: API Returns 500 Internal Server Error

**Expected Behavior**:
- Retry: Up to 3 times
- Backoff: 10s, 20s, 40s between retries
- After 3 failures: Status 502 Bad Gateway
- Log shows retry attempts

### Scenario 3: Network Timeout

**Expected Behavior**:
- Retry: Up to 3 times
- Timeout value: 30 seconds (per request)
- After 3 failures: Status 503 Service Unavailable
- Log shows timeout details

### Scenario 4: Malformed JSON Response

**Expected Behavior**:
- Status: 502 Bad Gateway
- Error message: "Bad gateway..."
- No retry (parsing error is permanent)
- Log shows JSON error details

---

## Validation Checklist

- [ ] Application starts without errors
- [ ] Swagger UI accessible at http://localhost:5000/swagger
- [ ] Endpoint responds to GET requests
- [ ] Response format matches specification
- [ ] API key loaded from user secrets (not hardcoded)
- [ ] Pagination handled correctly
- [ ] Categories aggregated by name
- [ ] Totals calculated correctly
- [ ] Most recent item identified correctly
- [ ] Zero-quantity items filtered
- [ ] Error responses are meaningful
- [ ] Logging works and shows context
- [ ] Retry logic works (can verify in tests)
- [ ] Timeout enforced (can test with slow endpoint)
- [ ] All unit tests pass
- [ ] No compiler warnings
- [ ] No sensitive data in logs

---

## Troubleshooting

### "Port 5000 Already in Use"
```bash
# Kill existing process
taskkill /F /IM dotnet.exe

# Or use different port
dotnet run --urls="http://localhost:5001"
```

### "API Key Not Found"
```bash
# Verify user secrets are initialized
dotnet user-secrets list

# If empty, reinitialize
dotnet user-secrets init
dotnet user-secrets set "InventoryApi:ApiKey" "..."
```

### "Cannot Connect to API"
```bash
# Verify API endpoint is reachable
curl https://stg.prologmobile.com/api/records?page=1&pageSize=1

# Check timeout setting
# Increase TimeoutSeconds in appsettings.json if needed
```

### "Tests Failing"
```bash
# Run with verbose output
dotnet test --verbosity detailed

# Check test logs for failure details
# Review git diff for recent changes
```

---

**Last Updated**: 2026-11-22

**Testing Frequency**: Before each commit and after API changes
