# Inventory Aggregation Service - README

## Overview

This is an ASP.NET Core 8.0 Web API that aggregates inventory records from the Prolog Mobile API and groups them by category. The service fetches paginated records, applies business logic aggregation, and returns structured JSON responses.

**Key Features**:
- 🔄 Pagination handling (sequential fetch of first page, parallel fetch of remainder)
- 🔁 Hand-written retry logic with exponential backoff
- 🔐 Bearer token authentication
- 📊 Category-based aggregation with totals
- 🛡️ Comprehensive error handling with meaningful HTTP status codes
- 📝 Structured logging throughout
- 🔒 Secrets management (API key outside source control)

---

## Project Structure

```
Hermes Test/
├── Program.cs                              # Dependency injection and startup
├── appsettings.json                        # Base configuration (non-sensitive)
│
├── Controllers/
│   └── InventoryController.cs              # HTTP endpoints
│
├── Services/
│   ├── IInventoryApiClient.cs              # Interface
│   ├── InventoryApiClient.cs               # Prolog API communication
│   ├── InventoryAggregationService.cs      # Business logic
│   ├── RetryPolicy.cs                      # Hand-written retry mechanism
│   └── ApiExceptions.cs                    # Custom exception classes
│
├── Models/
│   ├── Record.cs                           # API record DTO
│   ├── ApiResponse.cs                      # API response wrapper
│   ├── CategoryAggregate.cs                # Aggregated category result
│   ├── MostRecentlyUpdated.cs             # Most recent item in category
│   ├── AggregationResult.cs               # Root response object
│   └── ResponseEnvelope.cs                # Controller response wrapper
│
├── Configuration/
│   └── InventoryApiSettings.cs            # Settings configuration class
│
├── HermesTest.Tests/                       # Unit test project
│   ├── InventoryApiClientTests.cs
│   └── InventoryAggregationServiceTests.cs
│
└── README.md                               # This file
```

---

## Setup & Installation

### Prerequisites

- **SDK**: .NET 8.0 or later
  - Check: `dotnet --version`
  - Download: https://dotnet.microsoft.com/download/dotnet/8.0

### Step 1: Clone & Install

```bash
git clone <repository-url>
cd "Hermes Test"
dotnet restore
```

### Step 2: Configure User Secrets

User secrets securely store the API key **outside** the repository.

```bash
# Initialize user secrets (creates unique ID in .csproj)
dotnet user-secrets init

# Store the API key
dotnet user-secrets set "InventoryApi:ApiKey" "<your_api_key_here>"

# Verify (optional)
dotnet user-secrets list
```

**Note**: User secrets are stored locally at:
- **Windows**: `%APPDATA%\Microsoft\UserSecrets\{UserSecretsId}\secrets.json`
- **Linux/Mac**: `~/.microsoft/usersecrets/{UserSecretsId}/secrets.json`

### Step 3: Run the Application

```bash
# Development (with Swagger UI)
dotnet run --configuration Debug

# Production
dotnet run --configuration Release
```

**Server starts at**: http://localhost:5000 (HTTP) or https://localhost:5001 (HTTPS)

---

## API Endpoints

### GET `/api/inventory/aggregated`

Fetches and aggregates all inventory records from the Prolog API.
Responses are formatted as indented JSON.

**Example Response (Success - 200 OK)**:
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
          "name": "Laptop Model X",
          "lastUpdated": "2026-11-22T15:30:00Z"
        }
      },
      {
        "category": "Accessories",
        "totalInventoryValue": 2500.00,
        "availableRecordCount": 3,
        "mostRecentlyUpdated": {
          "recordId": "67890",
          "name": "USB-C Cable",
          "lastUpdated": "2026-11-21T10:15:00Z"
        }
      }
    ]
  },
  "error": null
}
```

**Error Response (Service Unavailable - 503)**:
```json
{
  "data": null,
  "error": "Service unavailable: Unable to reach the inventory service"
}
```

**Error Response (Bad Gateway - 502)**:
```json
{
  "data": null,
  "error": "Bad gateway: Invalid response from the inventory service"
}
```

**Error Response (Internal Server Error - 500)**:
```json
{
  "data": null,
  "error": "Internal server error"
}
```

---

## HTTP Status Codes

| Code | Scenario | Root Cause |
|------|----------|-----------|
| **200** | Success | Records fetched and aggregated successfully |
| **400** | Bad Request | Invalid request parameters |
| **401** | Unauthorized | Invalid or missing API key |
| **502** | Bad Gateway | API returned invalid/malformed response |
| **503** | Service Unavailable | Cannot reach Prolog API (network, timeout, 500/503) |
| **500** | Internal Error | Unexpected application error |

---

## Configuration

Configuration is loaded in this order (later overrides earlier):

1. **appsettings.json** (committed to repo, non-sensitive)
2. **User Secrets** (local, not in repo)
3. **Environment Variables** (optional, for CI/CD)

### Configuration Properties

| Setting | Type | Default | Purpose |
|---------|------|---------|---------|
| `BaseUrl` | string | https://stg.prologmobile.com | Prolog API base URL |
| `ApiKey` | string | (from secrets) | Bearer token for authentication |
| `MaxRetries` | int | 3 | Maximum retry attempts on transient failures |
| `RetryDelayMs` | int | 10000 | Initial backoff delay (10s, 20s, 40s exponential) |
| `TimeoutSeconds` | int | 30 | HTTP request timeout |
| `PageSize` | int | 20 | Records per page (1-25) |

---

## Running Tests

### Unit Tests

```bash
# Run all tests
dotnet test

# Run specific test class
dotnet test --filter "FullyQualifiedName~InventoryAggregationServiceTests"

# Run with verbose output
dotnet test --verbosity detailed

# Generate coverage report
dotnet test /p:CollectCoverage=true /p:CoverageFormat=cobertura
```

### Integration Testing

#### Using curl

```bash
# Success (assuming API key is valid)
curl -X GET http://localhost:5000/api/inventory/aggregated
```

#### Using Swagger UI

1. Start the application: `dotnet run`
2. Open: http://localhost:5000/swagger
3. Click on the endpoint and "Try it out"
4. Execute and view the response

---

## Architecture & Design Decisions

### Layered Architecture

```
HTTP Layer (InventoryController)
    ↓
Business Logic Layer (InventoryAggregationService)
    ↓
Data Access Layer (InventoryApiClient)
    ↓
External API (Prolog Mobile)
```

### Retry Strategy

**Hand-written retry logic**:
- **Max retries**: 3 attempts
- **Backoff**: Exponential (1s → 2s → 4s)
- **Transient errors**: 408, 429, 500, 503
- **Permanent errors**: 400, 401, 403, 404 (fail immediately)

### Pagination

**Sequential-first + parallel-remainder**:
- Fetches first page to determine total pages
- Fetches remaining pages in parallel using `Task.WhenAll`

### Authentication

**Bearer Token** via Authorization header:
```http
GET /api/records?page=1 HTTP/1.1
Authorization: Bearer <your_api_key_here>
```

---

## Logging

Structured logging with `ILogger<T>`:

| Level | Purpose |
|-------|---------|
| **Information** | Normal operations |
| **Debug** | Detailed flow info |
| **Warning** | Potential issues |
| **Error** | Failures and exceptions |

---

## Security

✅ **API Key Outside Source Control**
- Stored in user secrets (local, not in git)
- Loaded via configuration hierarchy

✅ **No Sensitive Data in Logs**
- API key never logged
- Error messages don't expose internals

✅ **HttpClientFactory**
- Reuses connections (not creating per-request)
- Managed by ASP.NET Core DI

---

## Troubleshooting

### **Port Already in Use**
```bash
# Windows
netstat -ano | findstr :5000
taskkill /PID <PID> /F
```

### **401 Unauthorized from Prolog API**
- Verify API key: `dotnet user-secrets list`
- Check Prolog staging environment accessibility
- Confirm Bearer token format

### **User Secrets Not Loading**
```bash
dotnet user-secrets clear
dotnet user-secrets init
dotnet user-secrets set "InventoryApi:ApiKey" "..."
```

### **Build Errors**
```bash
dotnet clean
dotnet build --configuration Debug
```

---

## Development Workflow

1. **Clone repo**: `git clone ...`
2. **Setup secrets**: `dotnet user-secrets set "InventoryApi:ApiKey" "..."`
3. **Run tests**: `dotnet test`
4. **Start app**: `dotnet run`
5. **Test endpoint**: Open Swagger at http://localhost:5000/swagger

---

## Performance

- **Connection Pooling**: HttpClientFactory reuses connections
- **Parallel Pagination**: Remaining pages fetched in parallel
- **Timeout**: 30-second default per HTTP request

**Expected Performance**:
- 157 total records (~8 pages at pageSize=20)
- Typical response time: 500ms - 1500ms (network dependent)

---

**Last Updated**: 2026-11-22
