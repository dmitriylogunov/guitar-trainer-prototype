# Instructions for Claude

## Environment Notes
- Development is on Windows, using PowerShell.
- Agents run `dotnet build` and `dotnet test GuitarTrainer.sln` themselves
  from PowerShell as part of their normal workflow.

## Development Workflow
1. Make code changes.
2. Build and run tests directly (`dotnet build`, `dotnet test GuitarTrainer.sln`).
3. Iterate on any build or test errors before finishing.

## Plan
- Implementation steps are defined in PLAN.md. Read ONLY its Workflow rules
  section and your own `### Step NN` block — do not read the whole plan.
  Follow the Workflow rules exactly.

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