# Folder Synchronization Tool

A C# console application that performs one-way, periodic synchronization from a source folder to a replica folder.

## Description

One-way periodic folder synchronization: replica becomes an exact mirror of source. The tool runs continuously, performing synchronization at specified intervals. All file operations (creation, copying, updating, deletion) are logged to both the console and a log file.

## Features

- **One-way synchronization**: Source -> Replica (replica is modified to match source exactly)
- **Periodic execution**: Runs continuously with configurable synchronization intervals
- **Efficient change detection**: Fast check using size + timestamp, SHA-256 verification only when needed
- **Comprehensive logging**: All operations logged to both console and file with timestamps
- **Recursive directory support**: Synchronizes entire directory trees
- **Safe cleanup**: Removes files and folders from replica that don't exist in source
- **Graceful shutdown**: Ctrl+C handling for clean exits

## Requirements

- **.NET 8.0 SDK** or later
- Windows, Linux, or macOS

## Building the Application

```bash
dotnet build
```

## Usage

The application requires exactly 4 command-line arguments:

```
FolderSync <source_path> <replica_path> <interval_seconds> <log_file_path>
```

### Arguments

1. **source_path**: Path to the source folder (must exist)
2. **replica_path**: Path to the replica folder (created if it doesn't exist)
3. **interval_seconds**: Synchronization interval in seconds (must be a positive integer)
4. **log_file_path**: Path to the log file (directory created if it doesn't exist)

### Example Usage

**Windows:**
```bash
dotnet run -- C:\MyDocuments C:\Backup 60 C:\Logs\sync.log
```

**Linux/macOS:**
```bash
dotnet run -- /home/user/documents /home/user/backup 60 /var/log/foldersync.log
```

**Running the compiled executable (after build):**
```bash
# Use Debug or Release depending on build configuration
dotnet bin/Release/net8.0/FolderSync.dll "C:\Source" "C:\Replica" 60 "C:\Logs\sync.log"
```

## How It Works

### Synchronization Process

Each synchronization cycle performs the following operations:

1. **Ensure replica exists**: Creates the replica folder if it doesn't exist
2. **Sync source to replica**:
   - Recursively walks the source directory tree
   - Creates missing directories in replica
   - For each file:
     - If missing in replica: copies the file
     - If exists in replica: performs change detection (see below)
       - If changed: overwrites the file in replica
       - If unchanged: no action needed
   - After copying/updating, sets replica file's `LastWriteTimeUtc` to match source
3. **Remove extra items from replica**:
   - Recursively walks the replica directory tree
   - Deletes files that don't exist in source
   - Deletes directories that don't exist in source
4. **Wait for interval**: Pauses for the specified number of seconds before next cycle

### Change Detection Strategy

The application uses an efficient two-stage approach to detect file changes:

1. **Fast check**: Compares file size and `LastWriteTimeUtc`
   - If **both** are equal -> files are treated as unchanged (no hashing needed)
   - This optimization avoids expensive hashing on every sync cycle

2. **Deep verification**: If size or timestamp differs -> computes SHA-256 hashes for both files
   - If hashes differ -> file has actually changed and needs updating
   - If hashes are equal -> file is unchanged (metadata mismatch only)

**Reason**: This strategy avoids hashing every file on every cycle (wasteful), while ensuring correctness whenever metadata differs. After copying/updating, the replica file's `LastWriteTimeUtc` is set to match the source, ensuring fast checks succeed on the next cycle.

**Known limitation**: The fast check can miss changes if file content is modified without changing size or timestamp (e.g., tools that preserve timestamps, or in-place edits of exact same size). This is a rare edge case in normal filesystem operations. A full hash on every cycle would eliminate this scenario but would be significantly more expensive. Future versions could add a `--strict` flag to enable full hashing for environments where this guarantee is required.

### Logging

All operations are logged with timestamps in the format `[yyyy-MM-dd HH:mm:ss]` to both console and log file:

- **CREATE_DIR**: New directory created in replica
- **COPY_FILE**: File copied from source to replica (new file)
- **UPDATE_FILE**: Existing file in replica overwritten due to content changes
- **DELETE_FILE**: File removed from replica (doesn't exist in source)
- **DELETE_DIR**: Directory removed from replica (doesn't exist in source)
- **ERROR**: Any errors or exceptions that occur

**Sample log output**:
```
[2026-01-07 10:30:00] === Starting synchronization ===
[2026-01-07 10:30:00] CREATE_DIR: G:\Coding\FolderSync\Replica\Documents
[2026-01-07 10:30:00] COPY_FILE: G:\...\Source\readme.txt -> G:\...\Replica\readme.txt
[2026-01-07 10:30:01] UPDATE_FILE: G:\Coding\FolderSync\Replica\config.ini
[2026-01-07 10:30:01] DELETE_FILE: G:\Coding\FolderSync\Replica\old_file.txt
[2026-01-07 10:30:02] === Synchronization completed ===
```

Logs are written to both:
- Console output (real-time monitoring)
- Log file (persistent record)

## Implementation Details

### No Third-Party Sync Libraries

This implementation uses only built-in .NET APIs:
- `System.IO` for file and directory operations
- `System.Security.Cryptography` for SHA-256 hashing
- No external synchronization/mirroring libraries

### Error Handling

- Invalid command-line arguments: Prints usage and exits
- Non-existent source folder: Prints error and exits
- File operation errors: Logged and synchronization continues
- Ctrl+C handling: Gracefully shuts down after current operation

### Thread Safety

- Logger uses lock synchronization for thread-safe logging
- Single-threaded synchronization (no concurrent file operations)

### Assumptions & Limitations

**Locked/permission-denied files**: If a file cannot be accessed due to locks or permissions, an error is logged and synchronization continues with remaining files. The locked file will be retried in the next sync cycle.

**Symlinks**: Symbolic links are not handled specially; behavior follows the underlying OS/.NET file APIs.

**Hidden/system files**: All files are included in synchronization, including hidden and system files. No filtering is applied based on file attributes.

**Empty directories**: Empty directories in the source are created in the replica. Empty directories in the replica that don't exist in source are deleted.

**Case sensitivity**: File/directory name matching follows the operating system's case sensitivity rules (case-insensitive on Windows, case-sensitive on Linux/macOS).

**Path nesting**: The replica path cannot be inside the source path (or vice versa). This prevents recursive synchronization and ensures proper operation. The application validates paths and rejects nested configurations.

## Stopping the Application

Press **Ctrl+C** to stop the synchronization. The application will:
- Complete the current operation
- Log the shutdown
- Exit gracefully

## Example Output

```
=== Folder Synchronization Tool ===
Source:       C:\MyDocuments
Replica:      C:\Backup
Interval:     30 seconds
Log File:     C:\Logs\sync.log

Press Ctrl+C to stop synchronization.

[2026-01-07 10:30:00] === Starting synchronization ===
[2026-01-07 10:30:00] Source: C:\MyDocuments
[2026-01-07 10:30:00] Replica: C:\Backup
[2026-01-07 10:30:00] CREATE_DIR: C:\Backup
[2026-01-07 10:30:00] CREATE_DIR: C:\Backup\Documents
[2026-01-07 10:30:00] COPY_FILE: C:\MyDocuments\Documents\notes.txt -> C:\Backup\Documents\notes.txt
[2026-01-07 10:30:00] COPY_FILE: C:\MyDocuments\Documents\report.pdf -> C:\Backup\Documents\report.pdf
[2026-01-07 10:30:00] COPY_FILE: C:\MyDocuments\readme.txt -> C:\Backup\readme.txt
[2026-01-07 10:30:01] === Synchronization completed ===
[2026-01-07 10:30:01] Waiting 30 seconds until next synchronization...
```
