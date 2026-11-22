# Hermes Test - Setup Verification Checklist

## ✅ What's Been Set Up

### .NET Configuration
- [x] .NET 8.0.428 SDK installed
- [x] Project targets net8.0
- [x] global.json created to lock SDK version
- [x] Build successful
- [x] Debug symbols (.pdb) generated

### Debug Files Created
- [x] `.vscode/launch.json` - Debug configurations
- [x] `.vscode/tasks.json` - Build tasks
- [x] `.vscode/settings.json` - C# settings
- [x] `.vscode/extensions.json` - Recommended extensions

### Project Structure
- [x] Core/ folder with ApplicationCore.cs
- [x] Models/ folder with BaseEntity.cs
- [x] Services/ folder with IService.cs
- [x] Program.cs configured to use the scaffold

## 🔧 What You Need to Do

### 1. Install Required VS Code Extensions
Open VS Code and install these extensions (or accept when prompted):

**Required:**
- **C# Dev Kit** (ms-dotnettools.csharp)
- **.NET Runtime Installer** (ms-dotnettools.vscode-dotnet-runtime)

**Optional but Recommended:**
- **.NET Interactive Notebooks** (ms-dotnettools.dotnet-interactive-vscode)
- **REST Client** (humao.rest-client) - for testing APIs later

**How to install:**
1. Press `Ctrl+Shift+X` to open Extensions
2. Search for "C# Dev Kit"
3. Click Install
4. Repeat for other extensions

### 2. Reload VS Code
After installing extensions:
1. Press `Ctrl+Shift+P`
2. Type "Reload Window"
3. Press Enter

### 3. Verify Debug Configuration
1. Set a breakpoint by clicking on line 3 in `Program.cs`
2. Press `F5` to start debugging
3. You should see the program stop at the breakpoint

### 4. Verify Tasks
1. Press `Ctrl+Shift+B`
2. Select "build" - it should compile successfully
3. Try "watch" to auto-recompile on file changes

## 📋 File Checklist

Required files should exist:
```
.vscode/
  ├── launch.json (DEBUG CONFIGURATION)
  ├── tasks.json (BUILD TASKS)
  ├── settings.json (C# SETTINGS)
  └── extensions.json (EXTENSION RECOMMENDATIONS)
bin/Debug/net8.0/
  ├── Hermes Test.dll (COMPILED ASSEMBLY)
  ├── Hermes Test.pdb (DEBUG SYMBOLS - ESSENTIAL FOR DEBUGGING)
  ├── Hermes Test.exe (EXECUTABLE)
  └── Hermes Test.runtimeconfig.json
global.json (SDK VERSION LOCK)
Hermes Test.csproj (PROJECT FILE)
Program.cs (ENTRY POINT)
```

## 🐛 If Debugging Still Doesn't Work

Try these steps:

1. **Clear VS Code cache:**
   ```
   Ctrl+Shift+P → "Developer: Clear Command Palette Cache"
   ```

2. **Reinstall C# extension:**
   - Uninstall: Right-click C# Dev Kit → Uninstall
   - Reload window
   - Reinstall from Extensions

3. **Check terminal PATH:**
   - Open VS Code terminal (Ctrl+`)
   - Type: `dotnet --info`
   - Should show version 8.0.428

4. **Manual debug test:**
   - Terminal: `dotnet run` should output the app correctly
   - If this works, it's an IDE configuration issue

## ✨ Next Steps

Once debugging works:
1. Set breakpoints and step through code
2. Add your business logic to Core/ApplicationCore.cs
3. Create data models in Models/
4. Implement services in Services/
5. Test with `F5` or `Ctrl+Shift+B`

**All required files are present and configured. You just need the C# extension!**
