# Hermes Test Project

A .NET 8.0 console application with a structured project layout.

## Project Setup

- **Framework**: .NET 8.0
- **SDK**: 8.0.428
- **Target**: net8.0

## Project Structure

```
Hermes Test/
├── Core/                 # Core application logic
│   └── ApplicationCore.cs
├── Models/               # Data models
│   └── BaseEntity.cs
├── Services/             # Service interfaces and implementations
│   └── IService.cs
├── .vscode/
│   ├── launch.json      # Debug configuration
│   ├── tasks.json       # Build tasks
│   └── settings.json    # VS Code settings
└── Program.cs           # Application entry point
```

## Building

To build the project:
```bash
dotnet build
```

## Running

To run the application:
```bash
dotnet run
```

## Debugging

The project is configured for debugging in VS Code:
1. Press `F5` to start debugging with breakpoints
2. The build task runs automatically before launching
3. The debug console will display output

## Development Tasks

Available VS Code tasks:
- **build**: Compile the project
- **publish**: Create a release build
- **watch**: Run with file watching (auto-reload on changes)

Access tasks via `Ctrl+Shift+B` or `Terminal > Run Task`.

## Next Steps

Ready to implement your Hermes application features:
1. Add your business logic to the `Core` folder
2. Create data models in the `Models` folder
3. Implement services in the `Services` folder
4. Update `Program.cs` to wire everything together
