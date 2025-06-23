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
- This is a Guitar Trainer application using WPF (.NET 8.0)
- Basic Pitch ONNX model is now included in the project (BasicPitch/saved_models/icassp_2022/nmp.onnx)
- The Basic Pitch integration is fully implemented

## Important Code Guidelines
- **NEVER** directly reference or import code from the `basic-pitch` or `basic-pitch-experiment` folders
- These folders are for reference only - use their contents as examples to understand the implementation
- All code must be self-contained within the GuitarTrainer project structure
- When implementing features inspired by basic-pitch examples, rewrite the code to fit the project's architecture

## Build and Run Instructions
Build: `dotnet build`
Run: `dotnet run --project src/GuitarTrainer.UI/GuitarTrainer.UI.csproj`