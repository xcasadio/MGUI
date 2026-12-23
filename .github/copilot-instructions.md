# Shell tools available

The repository is developed on Windows.

Available tools:
- `rg` / ripgrep is installed and should be preferred for fast code search.
- `rtk` is installed and should be used when command output may be large or noisy.
- `fd` is installed and must be preferred for file discovery.
- `jq` is installed and must be used for JSON inspection.
- `yq` is installed and must be used for YAML/XML/INI/CSV inspection.
- `ast-grep` is installed and should be used for structural code search when plain text search would be too noisy.

Usage rules:
- Prefer `rg "pattern" .` for precise code search.
- Prefer `rtk rg "pattern" .` when the search may return a lot of output.
- Prefer `rtk git status`, `rtk git diff`, and `rtk git log` for Git commands.
- If `rtk` fails or is unavailable, fall back to the normal command.
- If `rg` fails or is unavailable, fall back to VS Code search or PowerShell search.
- Never run broad recursive listing commands like `dir /s`, `tree /f`, or unfiltered `Get-ChildItem -Recurse`.
- Prefer `fd` with extension and depth filters.
- Prefer `rg` with path, glob, context, and file-type filters.
- Prefer `jq`/`yq` to extract only relevant fields from structured files.

At the start of a task, the agent may verify tools with:
- `rg --version`
- `rtk --version`
- `rtk gain`
- `fd --version`
- `jq --version`
- `yq --version`
- `ast-grep --version`

# RTK usage rules

Before running shell commands, prefer RTK-wrapped commands to reduce context noise.

Use:
- `rtk git status` instead of `git status`
- `rtk git diff` instead of `git diff`
- `rtk git log -n 20` instead of `git log -n 20`
- `rtk grep "pattern" .` instead of `rg "pattern" .` when the output may be large
- `rtk test <command>` for verbose test commands
- `rtk dotnet test` or `rtk test "dotnet test"` for .NET test output if supported

At the start of a task, verify RTK is available with:
- `rtk --version`
- `rtk gain`

If RTK is not available, fall back to normal commands.

# Test runs and native resources

A test process that leaks USER objects can take the Windows shell down (incident of 2026-12-23, ADR-0049).

- Run targeted tests first: `dotnet test MGUI.Tests/MGUI.Tests.csproj --filter "FullyQualifiedName~MGUI.Tests.<Folder>."`.
- Do not run the whole of `MGUI.Tests` after every task. Run it as final validation only, and never in two working trees at once.
- GPU tests (`[GpuFact]`, `[GpuTheory]`, category `Graphics`) run one at a time; never read `GpuDeviceHost.Instance` during test discovery.
- A GPU test that cannot run is skipped with `GPU TEST NOT RUN` and the cause in its displayed name. On a machine with a GPU, report it: it is a defect.
- Never loop on a failing test run: read the failure, do not retry automatically.
- Stop the child processes you started, by process id, never by image name.
- Report at once, and stop, when a test process exhausts a resource (`Win32Exception 1158`, USER or GDI objects near 10 000).
- Inside CasaEngine, `Tools/test-resources/run-test-groups.sh` runs namespace groups under a watchdog; use it for `MGUI.Tests` too.

