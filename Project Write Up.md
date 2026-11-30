The following is meant as a human written write up of my project experience. While the AI summaries have their advantages it doesn't explain my overarching thoughts and plans regarding this project and the considerations around it.

How to run the application is already documented, but for consolidation:
## Setup & Installation

### Prerequisites

- **SDK**: .NET 8.0 or later
  - Check: `dotnet --version`
  - Download: https://dotnet.microsoft.com/download/dotnet/8.0

### Step 1: Clone & Install

```bash
git clone <repository-url>
cd "InventoryAggregator"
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

As for the overall architecture; I wanted to keep to a simple MVC architecture, with the V (View) part admittedly not being super relevant. The Program file takes in and sets all the dependancy injectables including logging and the actual services that are doing the work. The models for the data are separated from the actual logic so they can be adjusted as needed without requring additional changes throughout the code base. 

The bulk of the work is done in the `InventoryApiClient` in terms of calling your endpoint to get our data. It injects the retry policy without implementing any of that logic itself to maintain separation of concerns. The `InventoryAggregationService` is then responsible for handling the data`InventoryApiClient` acquired and sorting it into the correct display models. The `InventoryController` is setup with Templating and stands up the local endpoint for displaying the aggregated data on my side.

Exceptions were hand written as opposed to using any sort of service. I personally like having better control over how exceptions are handled and the information from them disseminated. No service is used to handle that; I am just using the public objects when needed.


Now there are several limitations that I am aware of: First and formost: right now it does not have a good way of handling API changes on the client side. So if you change your APIs, the errors can be handled but work would stop. Ideally in a more complete project there would be an additional "Anti-Corruption Layer", a sort of service that has a static contract my API calls would go against while the implementation details are handled in the AC Layer to isolate refactors when endpoints are updated.

I am also not handling much in the way of caching to speed up subsequent calls, and I am not really doing anything to validate the data beyond error handling. So if you changed your APIs to return garbage data, then my program will take what it gets and display it best it can.

As this is effectively a prototype, I also did not take too much time to handle encapsalation which does leave things vulnerable when another developer goes to make changes. And mixing with the above points: if this wasn't a prototype/test I would prefer to have some sort of additional permissions verification per user instead of the just the API key for the project.

In terms of what I would do differently: I would want to work more closely with ya'll for the API to keep the testing loop tight and verify different things along the way. ___ I am not counting any future enhancements or the limitations I mentioned above as my expectation would be to work on those features in "future sprints". I would also rather remake this as a more simple console application that could be ran locally, call the right endpoints, and then display the results.