using System.Security.Cryptography;

namespace FolderSync;

public static class FileHasher
{
    public static string ComputeFileHash(string filePath)
    {
        using var sha256 = SHA256.Create();
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var hashBytes = sha256.ComputeHash(stream);
        return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
    }

    public static bool AreFilesIdentical(string file1, string file2)
    {
        var fileInfo1 = new FileInfo(file1);
        var fileInfo2 = new FileInfo(file2);

        // Skip hashing if size and timestamp match
        if (fileInfo1.Length == fileInfo2.Length &&
            fileInfo1.LastWriteTimeUtc == fileInfo2.LastWriteTimeUtc)
        {
            return true;
        }

        // Verify content changes with SHA-256 hash comparison
        var hash1 = ComputeFileHash(file1);
        var hash2 = ComputeFileHash(file2);

        return hash1 == hash2;
    }
}
