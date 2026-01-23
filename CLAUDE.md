# CLAUDE.md - HardlinkAnalyzer Project Guide

## Project Overview

HardlinkAnalyzer is a cross-platform .NET console application that analyzes directories and manages hard links between files. It identifies duplicate files, generates correction plans, and creates hard links to save disk space.

## Tech Stack

- **Framework**: .NET 10.0
- **Language**: C# with nullable reference types
- **Platform**: Cross-platform (Windows, Linux, macOS)
- **Build**: `dotnet build` / `dotnet run`

## Project Structure

```
/
├── src/                    # Source code
│   ├── Core/               # Core analysis logic
│   │   ├── HardlinkAnalyzer.cs
│   │   ├── OptimizedHardlinkAnalyzer.cs
│   │   └── UniqueFilesAnalyzer.cs
│   ├── Services/           # Services and utilities
│   │   ├── HardlinkCorrector.cs
│   │   ├── FileHelper.cs
│   │   └── FileFilter.cs
│   ├── Cache/              # Caching system
│   │   ├── FileHashCache.cs
│   │   └── OptimizedFileHashCache.cs
│   ├── Config/             # Configuration
│   │   └── PerformanceConfig.cs
│   └── Program.cs          # Entry point
├── docs/                   # Documentation (Markdown)
│   ├── README.md
│   ├── PERFORMANCE_GUIDE.md
│   └── SEGFAULT_FIX.md
├── static/                 # Static web documentation (Azure Static Web Apps)
│   ├── index.html
│   ├── guide.html
│   ├── api.html
│   └── css/styles.css
├── .github/                # GitHub configuration
├── .vscode/                # VS Code configuration
├── HardlinkAnalyzer.csproj # Project file
└── ScriptServer.sln        # Solution file
```

## Build & Run Commands

```bash
# Build the project
dotnet build

# Run with commands
dotnet run -- analyze "/path/to/A" "/path/to/B"
dotnet run -- analyze-fast "/path/to/A" "/path/to/B"
dotnet run -- unique "/path/to/A" "/path/to/B"
dotnet run -- copy-unique "/path/to/A" "/path/to/B" [--dry-run] [--yes]
dotnet run -- apply
dotnet run -- verify "/path/file1" "/path/file2"
dotnet run -- cache-stats
dotnet run -- clean
```

## Key Architecture Decisions

1. **Cross-platform support**: Uses P/Invoke for Windows (`CreateHardLinkW`) and Unix (`link()` syscall)
2. **Persistent caching**: SHA256 hash caching with metadata to avoid recalculating hashes
3. **Performance optimization**: Quick hash mode for large files (>100MB) - partial hash before full
4. **Modular design**: Separate analyzers, services, and caching layers

## Code Style Guidelines

- Use C# nullable reference types (`<Nullable>enable</Nullable>`)
- Async/await for all I/O operations
- French comments are acceptable (project origin)
- Use meaningful variable names
- Handle cross-platform differences explicitly

## Important Files

- `Program.cs`: CLI command routing and entry point
- `HardlinkAnalyzer.cs`: Standard analysis logic
- `OptimizedHardlinkAnalyzer.cs`: Large file optimization with quick hash
- `UniqueFilesAnalyzer.cs`: Unique file detection and linking
- `HardlinkCorrector.cs`: Cross-platform hard link creation
- `FileHashCache.cs`: Persistent hash caching system

## Testing Workflow

```bash
# Create test directories
mkdir test_A test_B

# Add test files
echo "identical content" > test_A/file1.txt
echo "identical content" > test_B/file1.txt

# Run analysis
dotnet run -- analyze test_A test_B

# Apply corrections
dotnet run -- apply

# Verify hard links
dotnet run -- verify test_A/file1.txt test_B/file1.txt
```

## Generated Files (gitignored)

- `hardlink_fix_plan.txt` - Correction plan
- `unique_files_report.txt` - Unique files report
- `.hardlink_cache.json` - Hash cache
- `/bin`, `/obj` - Build artifacts

## Common Issues

1. **Segmentation faults on Unix**: P/Invoke issues resolved - see `docs/SEGFAULT_FIX.md`
2. **Large file performance**: Use `analyze-fast` command for files >100MB
3. **Permission errors**: Ensure write access to both directories for hard link creation
