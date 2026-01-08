namespace FolderSync;

/// <summary>
/// Synchronizes source to replica using two-stage change detection:
/// 1. Fast check: size + timestamp (skip hashing if both match)
/// 2. Deep check: SHA-256 hash (verify actual content changes)
/// 3. Timestamp preservation: copy source timestamp to replica (enables fast check next cycle)
/// </summary>
public class FolderSynchronizer
{
    private readonly string _sourcePath;
    private readonly string _replicaPath;
    private readonly Logger _logger;

    public FolderSynchronizer(string sourcePath, string replicaPath, Logger logger)
    {
        _sourcePath = sourcePath;
        _replicaPath = replicaPath;
        _logger = logger;
    }

    public void Synchronize()
    {
        try
        {
            _logger.Log("=== Starting synchronization ===");
            _logger.Log($"Source: {_sourcePath}");
            _logger.Log($"Replica: {_replicaPath}");

            if (!Directory.Exists(_sourcePath))
            {
                _logger.LogError($"Source directory does not exist: {_sourcePath}");
                return;
            }

            // Validate paths to prevent recursive synchronization
            if (ArePathsEqual(_sourcePath, _replicaPath))
            {
                _logger.LogError("Source and replica cannot be the same path");
                return;
            }

            if (IsPathInside(_replicaPath, _sourcePath))
            {
                _logger.LogError($"Replica path cannot be inside source path: {_replicaPath} is inside {_sourcePath}");
                return;
            }

            if (IsPathInside(_sourcePath, _replicaPath))
            {
                _logger.LogError($"Source path cannot be inside replica path: {_sourcePath} is inside {_replicaPath}");
                return;
            }

            if (!Directory.Exists(_replicaPath))
            {
                // Resolve type collision if file exists at replica root path
                if (File.Exists(_replicaPath))
                {
                    DeleteFile(_replicaPath);
                    _logger.LogFileDeleted(_replicaPath);
                }

                Directory.CreateDirectory(_replicaPath);
                _logger.LogDirectoryCreated(_replicaPath);
            }

            SyncSourceToReplica(_sourcePath, _replicaPath);
            RemoveExtraItemsFromReplica(_sourcePath, _replicaPath);

            _logger.Log("=== Synchronization completed ===");
        }
        catch (Exception ex)
        {
            _logger.LogError("Synchronization failed", ex);
        }
    }

    private void SyncSourceToReplica(string sourceDir, string replicaDir)
    {
        var sourceDirectory = new DirectoryInfo(sourceDir);

        foreach (var sourceSubDir in sourceDirectory.GetDirectories())
        {
            var replicaSubDir = Path.Combine(replicaDir, sourceSubDir.Name);

            if (!Directory.Exists(replicaSubDir))
            {
                // Resolve type collision: remove file if directory expected
                if (File.Exists(replicaSubDir))
                {
                    DeleteFile(replicaSubDir);
                    _logger.LogFileDeleted(replicaSubDir);
                }

                Directory.CreateDirectory(replicaSubDir);
                _logger.LogDirectoryCreated(replicaSubDir);
            }

            SyncSourceToReplica(sourceSubDir.FullName, replicaSubDir);
        }

        foreach (var sourceFile in sourceDirectory.GetFiles())
        {
            var replicaFile = Path.Combine(replicaDir, sourceFile.Name);

            try
            {
                // Resolve type collision: remove directory if file expected
                if (Directory.Exists(replicaFile))
                {
                    DeleteDirectory(replicaFile);
                    _logger.LogDirectoryDeleted(replicaFile);
                }

                if (!File.Exists(replicaFile))
                {
                    File.Copy(sourceFile.FullName, replicaFile, overwrite: false);
                    File.SetLastWriteTimeUtc(replicaFile, sourceFile.LastWriteTimeUtc);
                    _logger.LogFileCopied(sourceFile.FullName, replicaFile);
                }
                else
                {
                    if (!FileHasher.AreFilesIdentical(sourceFile.FullName, replicaFile))
                    {
                        ClearReadOnlyAttribute(replicaFile);
                        File.Copy(sourceFile.FullName, replicaFile, overwrite: true);
                        File.SetLastWriteTimeUtc(replicaFile, sourceFile.LastWriteTimeUtc);
                        _logger.LogFileUpdated(sourceFile.FullName, replicaFile);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Failed to sync file {sourceFile.FullName}", ex);
            }
        }
    }

    private void RemoveExtraItemsFromReplica(string sourceDir, string replicaDir)
    {
        if (!Directory.Exists(replicaDir))
        {
            return;
        }

        var replicaDirectory = new DirectoryInfo(replicaDir);

        foreach (var replicaFile in replicaDirectory.GetFiles())
        {
            var sourceFile = Path.Combine(sourceDir, replicaFile.Name);

            if (!File.Exists(sourceFile))
            {
                try
                {
                    DeleteFile(replicaFile.FullName);
                    _logger.LogFileDeleted(replicaFile.FullName);
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to delete file {replicaFile.FullName}", ex);
                }
            }
        }

        foreach (var replicaSubDir in replicaDirectory.GetDirectories())
        {
            var sourceSubDir = Path.Combine(sourceDir, replicaSubDir.Name);

            if (!Directory.Exists(sourceSubDir))
            {
                try
                {
                    DeleteDirectory(replicaSubDir.FullName);
                    _logger.LogDirectoryDeleted(replicaSubDir.FullName);
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to delete directory {replicaSubDir.FullName}", ex);
                }
            }
            else
            {
                RemoveExtraItemsFromReplica(sourceSubDir, replicaSubDir.FullName);
            }
        }
    }

    private void DeleteFile(string filePath)
    {
        ClearReadOnlyAttribute(filePath);
        File.Delete(filePath);
    }

    private void DeleteDirectory(string dirPath)
    {
        // Best-effort clearing of read-only attributes before deletion
        try
        {
            foreach (var file in Directory.GetFiles(dirPath, "*", SearchOption.AllDirectories))
            {
                ClearReadOnlyAttribute(file);
            }
        }
        catch
        {
            // Continue with deletion even if enumeration fails
        }

        Directory.Delete(dirPath, recursive: true);
    }

    private void ClearReadOnlyAttribute(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }
        }
        catch
        {
            // Silently ignore attribute clearing failures
        }
    }

    private bool ArePathsEqual(string path1, string path2)
    {
        try
        {
            var fullPath1 = Path.GetFullPath(path1).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fullPath2 = Path.GetFullPath(path2).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            return string.Equals(fullPath1, fullPath2, comparison);
        }
        catch
        {
            return false;
        }
    }

    private bool IsPathInside(string childPath, string parentPath)
    {
        try
        {
            var childFullPath = Path.GetFullPath(childPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var parentFullPath = Path.GetFullPath(parentPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            return childFullPath.StartsWith(parentFullPath + Path.DirectorySeparatorChar, comparison);
        }
        catch
        {
            return false;
        }
    }
}
