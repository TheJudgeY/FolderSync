namespace FolderSync;

public class Logger : IDisposable
{
    private readonly StreamWriter _fileWriter;
    private readonly object _lockObject = new object();

    public Logger(string logFilePath)
    {
        try
        {
            var logDirectory = Path.GetDirectoryName(logFilePath);
            if (!string.IsNullOrEmpty(logDirectory) && !Directory.Exists(logDirectory))
            {
                Directory.CreateDirectory(logDirectory);
            }

            _fileWriter = new StreamWriter(logFilePath, append: true)
            {
                AutoFlush = true
            };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: Failed to initialize log file: {ex.Message}");
            throw;
        }
    }

    public void Log(string message)
    {
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        var logEntry = $"[{timestamp}] {message}";

        lock (_lockObject)
        {
            Console.WriteLine(logEntry);
            _fileWriter.WriteLine(logEntry);
        }
    }

    public void LogError(string message, Exception? ex = null)
    {
        var errorMessage = ex != null ? $"{message}: {ex.Message}" : message;
        Log($"ERROR: {errorMessage}");
    }

    public void LogFileCopied(string sourcePath, string destPath)
    {
        Log($"COPY_FILE: {sourcePath} -> {destPath}");
    }

    public void LogFileUpdated(string sourcePath, string destPath)
    {
        Log($"UPDATE_FILE: {sourcePath} -> {destPath}");
    }

    public void LogFileDeleted(string filePath)
    {
        Log($"DELETE_FILE: {filePath}");
    }

    public void LogDirectoryCreated(string dirPath)
    {
        Log($"CREATE_DIR: {dirPath}");
    }

    public void LogDirectoryDeleted(string dirPath)
    {
        Log($"DELETE_DIR: {dirPath}");
    }

    public void Dispose()
    {
        _fileWriter?.Dispose();
    }
}
