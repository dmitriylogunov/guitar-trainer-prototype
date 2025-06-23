# Instructions for Claude

## Environment Notes
- This project is being developed in WSL (Windows Subsystem for Linux)
- **IMPORTANT**: `dotnet build` and `dotnet run` commands do not work from WSL for WPF projects
- The user will run all .NET commands manually from PowerShell
- Claude should provide the commands but not execute them

## Development Workflow
1. Make code changes in WSL
2. User will build and run from PowerShell
3. User will report any build errors back to Claude

## Project Notes
- This is a Guitar Trainer application using WPF (.NET 6.0)
- Requires Basic Pitch ONNX model and experiment code to be copied separately
- The Basic Pitch integration currently has a placeholder implementation