# Inventory Aggregation Service - Implementation Plan

**Project**: Prolog Mobile Take-Home Assignment  
**Date**: 2026-11-22  
**Target Framework**: .NET 8.0  
**Test Framework**: NUnit  
**Resilience Strategy**: Hand-written retry logic  

---

## API Connection Details

**Base URL**: https://stg.prologmobile.com/  
**Endpoint**: GET /api/records  
**Query Parameters**:
- `page` (integer, 1-based, default: 1)
- `pageSize` (integer, 1-25, default: 20)

**API Key**: Configured via user secrets (not in source code)

**Expected Dataset**:
- Total records: 157
- Total pages (at pageSize=20): 8
- Record fields: id, name, category, price, quantity, lastUpdated

---

## Architecture Overview

```
Program.cs (Dependency Injection Configuration)
    ├── HttpClientFactory registration
    ├── Service registrations (DI container)
    └── Middleware setup

Controllers/
    └── InventoryController.cs
        └── GET /api/inventory/aggregated

Services/
    ├── InventoryAggregationService.cs (Business Logic - PURE)
    │   └── Receives IEnumerable<Record>
    │   └── Returns List<CategoryAggregate>
    │   └── No HTTP knowledge
    │
    └── InventoryApiClient.cs (HTTP Communication)
        └── Implements IInventoryApiClient
        └── Handles pagination internally
        └── Handles retries and errors
        └── Returns IEnumerable<Record>

Models/DTOs/
    ├── Record.cs (from API)
    ├── ApiResponse.cs (from API)
    ├── CategoryAggregate.cs (our response)
    ├── MostRecentlyUpdated.cs (DTO)
    └── AggregationResult.cs (wrapper)

Configuration/
    └── IInventoryApiClient (Interface)

Tests/
    ├── InventoryAggregationServiceTests.cs (NUnit)
    └── InventoryApiClientTests.cs (NUnit)
```

---

## Implementation Phases

### PHASE 1: Models & Interfaces (No external calls)

**Goals**:
- Define all DTOs/Models
- Create service interfaces
- Design dependency injection structure

**Tasks**:
1. Create `Models/Record.cs` - API record model
2. Create `Models/ApiResponse.cs` - Pagination wrapper from API
3. Create `Models/CategoryAggregate.cs` - Our aggregated response model
4. Create `Models/MostRecentlyUpdated.cs` - Single record details
5. Create `Models/AggregationResult.cs` - Root response wrapper
6. Create `Services/IInventoryApiClient.cs` - Interface
7. Create `Configuration/InventoryApiSettings.cs` - Config model
8. Plan: Review structure, verify all models align with spec

**Decisions Made**:
- Following spec format exactly for response shape
- Using nullable reference types (Nullable="enable" in csproj)
- ISO 8601 date strings from API (no parsing to DateTime yet)

---

### PHASE 2: Business Logic & Unit Tests

**Goals**:
- Implement pure aggregation logic
- Test thoroughly (no HTTP mocking needed)
- Verify correctness with known datasets

**Tasks**:
1. Create `Services/InventoryAggregationService.cs`
   - Method: `AggregateRecords(IEnumerable<Record> records) -> List<CategoryAggregate>`
   - Logic: 
     - Filter: quantity > 0
     - Group: by category
     - Calculate: totalInventoryValue = sum(price * quantity)
     - Calculate: availableRecordCount = count
     - Find: mostRecentlyUpdated by lastUpdated (lexical comparison of ISO string)
     - Return: items list

2. Create `Tests/InventoryAggregationServiceTests.cs` (NUnit)
   - Test case 1: Empty input → empty categories
   - Test case 2: Single record → single category with that record
   - Test case 3: Multiple categories → grouped correctly
   - Test case 4: Filter zero quantities → excluded from results
   - Test case 5: Total inventory value calculation → correct sum
   - Test case 6: Most recently updated → correct record by lastUpdated
   - Test case 7: Mixed quantities with zeros → only positive contribute

**Decisions Made**:
- Pure function: no side effects, fully testable
- Input: IEnumerable (lazy, flexible)
- Output: List<CategoryAggregate> (materialized for JSON serialization)
- lastUpdated comparison: ISO 8601 string comparison (works for UTC timestamps)

---

### PHASE 3: HTTP Client & Resilience

**Goals**:
- Fetch all pages from API
- Handle pagination internally (caller doesn't know about pages)
- Implement hand-written retry logic
- Handle errors gracefully

**Tasks**:
1. Create `Services/InventoryApiClient.cs`
   - Method: `GetAllRecordsAsync() -> IAsyncEnumerable<Record>`
   - Handle pagination loop:
     - Start at page 1
     - Track totalPages from first response
     - Continue until all pages fetched
     - Yield records as they come in
   
   - Retry strategy (hand-written):
     - On transient failure (network timeout, 500, 503): retry up to 3 times
     - Exponential backoff: wait 1s, 2s, 4s between retries
     - On permanent failure (400, 401, 404): fail immediately
     - On catastrophic failure: propagate to caller
   
   - Error handling:
     - Log failures
     - Throw custom exceptions or return meaningful errors
     - Don't swallow exceptions (let controller handle them)

2. Create `Tests/InventoryApiClientTests.cs` (NUnit)
   - Mock the HTTP responses using test doubles/stubs
   - Test case 1: Successful pagination (simulate all 8 pages)
   - Test case 2: Transient failure on page 2 → retry succeeds
   - Test case 3: Persistent failure → give up after 3 retries
   - Test case 4: Invalid page parameter → no retry
   - Test case 5: Empty page (no records) → handled gracefully
   - Test case 6: Malformed JSON → parsing error

**Decisions Made**:
- Async/await throughout (IAsyncEnumerable for streaming results)
- Use HttpClient from IHttpClientFactory (injected)
- API key: passed in Authorization header or query param (need to decide)
- Max retries: 3
- Backoff: exponential (1s, 2s, 4s)
- Transient status codes: 408, 429, 500, 503
- Permanent status codes: 400, 401, 403, 404

**Remaining Question**: API key delivery method?
- Option A: Authorization header `X-API-Key: <key>`
- Option B: Query parameter `?apiKey=<key>`
- Option C: Custom header `Api-Key: <key>`
- Assuming Option A (most secure, typical REST pattern)

---

### PHASE 4: HTTP Endpoint & DI Wiring

**Goals**:
- Create controller endpoint
- Wire up dependency injection
- Handle errors at HTTP level
- Return meaningful error responses

**Tasks**:
1. Create `Controllers/InventoryController.cs`
   - GET `/api/inventory/aggregated`
   - Inject: IInventoryApiClient, InventoryAggregationService
   - Flow:
     ```
     1. Try to fetch all records via client
     2. Aggregate them via service
     3. Return 200 with AggregationResult
     ```
   - Error handling:
     - API unreachable: return 503 with error message
     - API returns errors: return 502 with details
     - Processing error: return 500 with generic message
     - Never return raw exception

2. Update `Program.cs`
   - Register HttpClient with factory
   - Register IInventoryApiClient
   - Register InventoryAggregationService
   - Add logging
   - Add error handling middleware (optional for take-home)

3. Create exception classes (optional but clean)
   - InventoryApiException (base)
   - ApiCommunicationException (network/connectivity)
   - ApiResponseException (bad data/response)

**Decisions Made**:
- Endpoint: GET /api/inventory/aggregated
- Response: JSON with "categories" array
- Error responses: Meaningful JSON messages (not HTML error pages)
- Logging: Console/structured logging for debugging

---

### PHASE 5: Configuration & Secrets Management

**Goals**:
- Keep API key out of source code
- Support multiple environments (dev, staging, prod)
- Document setup process

**Tasks**:
1. Add NuGet: `Microsoft.Extensions.Configuration.UserSecrets`
2. Initialize user secrets: `dotnet user-secrets init`
3. Store API key: `dotnet user-secrets set "InventoryApi:ApiKey" "20a5b2bc-..."`
4. Create `Configuration/InventoryApiSettings.cs`
   - Properties: BaseUrl, ApiKey, MaxRetries, RetryDelayMs, Timeout
5. Update `Program.cs` to load from appsettings.json + user secrets
6. Create `.gitignore` entry to prevent secrets file commits
7. Update README with secrets setup instructions

**Decisions Made**:
- User secrets for local development (safe)
- appsettings.json for non-sensitive defaults (committed)
- Environment variables as fallback (for CI/prod)

---

### PHASE 6: Final Integration & Polish

**Goals**:
- Verify end-to-end flow
- Run all tests
- Ensure no blocking async calls
- Error scenarios work

**Tasks**:
1. Test full flow: Controller → Service → Client → API → Response
2. Test error scenarios:
   - API down: should return 503
   - API returns 400: should return 502
   - API timeout: should retry, then return 503
3. Verify async/await (use ConfigureAwait where appropriate)
4. Performance: Ensure pagination doesn't load all into memory at once
5. Run full test suite

**Decisions Made**:
- Streaming with IAsyncEnumerable (memory efficient)
- ConfigureAwait(false) in library code (best practice)

---

### PHASE 7: Documentation

**Goals**:
- Clear setup and run instructions
- Architecture explanation
- Assumptions documented

**Tasks**:
1. Update existing README.md with:
   - Project overview
   - Setup instructions (SDK, secrets, running)
   - How to run tests
   - Endpoint documentation
   - Example curl request

2. Create ARCHITECTURE.md:
   - Diagram of main components
   - Why we split services this way
   - Design decisions explained

3. Create ASSUMPTIONS_AND_LIMITATIONS.md:
   - Pagination approach (sequential, not parallel)
   - Retry strategy (3 attempts, exponential backoff)
   - ISO 8601 string comparison for "most recent"
   - No caching (would add complexity)
   - No duplicate ID detection (assume API provides clean data)
   - No data persistence (in-memory aggregation)
   - What would be done with more time

---

## Remaining Questions Before We Code

1. **API Key Header Name**: 
   - Should it be `X-API-Key`, `Authorization` with Bearer, or `Api-Key`?
   - Assuming `X-API-Key` based on typical patterns.

2. **Retry on Specific Errors**:
   - Should we retry on 429 (rate limit)? Or fail immediately?
   - Assuming yes, treat 429 as transient.

3. **Pagination Approach**:
   - Sequential fetch (one after another)? Or parallel with Task.WhenAll?
   - Assuming sequential (simpler, safer for take-home).

4. **Data Consistency Validation**:
   - Should we validate totalRecords == sum of records across pages?
   - Should we detect duplicate IDs?
   - Assuming yes for validation, document as "Known Limitation" if not implementing.

5. **Logging Level**:
   - Console.WriteLine, ILogger, or structured logging (Serilog)?
   - Assuming ILogger (built into .NET Core).

---

## File Structure Overview

```
Hermes Test/
├── Program.cs (DI, middleware)
├── Global.json (SDK 8.0.428)
├── Hermes Test.csproj
├── README.md (updated)
├── IMPLEMENTATION_PLAN.md (this file)
│
├── Models/
│   ├── Record.cs
│   ├── ApiResponse.cs
│   ├── CategoryAggregate.cs
│   ├── MostRecentlyUpdated.cs
│   └── AggregationResult.cs
│
├── Services/
│   ├── IInventoryApiClient.cs
│   ├── InventoryApiClient.cs
│   └── InventoryAggregationService.cs
│
├── Configuration/
│   └── InventoryApiSettings.cs
│
├── Controllers/
│   └── InventoryController.cs
│
├── Tests/ (or HermesTest.Tests.csproj if separate project)
│   ├── InventoryAggregationServiceTests.cs
│   └── InventoryApiClientTests.cs
│
└── Core/, Services/, Models/ (from initial scaffold - can repurpose or delete)
```

---

## Decision Summary Table

| Aspect | Decision | Rationale |
|--------|----------|-----------|
| Framework | .NET 8 LTS | Current, supported, long-term stability |
| Test Framework | NUnit | Your preference, well-suited for .NET |
| Resilience | Hand-written retry | Exercise understanding, full control |
| HTTP Client | IHttpClientFactory | Required by spec, best practice |
| DI Container | Built-in (.NET DI) | Standard, no external dependencies |
| Pagination | Sequential fetch | Simpler, safer, adequate for 157 records |
| Max Retries | 3 | Reasonable balance of resilience vs. latency |
| Backoff Strategy | Exponential (1s, 2s, 4s) | Standard pattern, avoids thundering herd |
| Transient Errors | 408, 429, 500, 503 | Recoverable conditions |
| Permanent Errors | 400, 401, 403, 404 | Don't retry, fail fast |
| Async Pattern | IAsyncEnumerable | Memory efficient, non-blocking |
| Secrets Management | User Secrets + Env Vars | Secure, flexible, no source control leaks |
| Logging | ILogger | Built-in, standard .NET practice |
| Response Format | Exact spec format | Predictable, matches requirements |

---

## Next Steps

1. ✅ Confirm above decisions
2. ⏭️ **Phase 1 - START HERE**: Create all models and interfaces (no code generation, your direction)
3. Phase 2: Implement aggregation logic + unit tests
4. Phase 3: Implement API client + retries
5. Phase 4: Create endpoint + wire DI
6. Phase 5: Setup secrets
7. Phase 6: Integration testing
8. Phase 7: Documentation

**Ready to start Phase 1?** Once you confirm the architecture looks good and you're ready to implement, let me know and we'll move step-by-step through each file.
