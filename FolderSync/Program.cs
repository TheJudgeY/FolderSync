namespace FolderSync;

class Program
{
    static void Main(string[] args)
    {
        if (args.Length != 4)
        {
            PrintUsage();
            Environment.Exit(1);
        }

        var sourcePath = args[0];
        var replicaPath = args[1];
        var intervalSeconds = args[2];
        var logFilePath = args[3];

        if (!int.TryParse(intervalSeconds, out int interval) || interval <= 0)
        {
            Console.WriteLine("ERROR: Synchronization interval must be a positive integer (seconds).");
            PrintUsage();
            Environment.Exit(1);
        }

        if (!Directory.Exists(sourcePath))
        {
            Console.WriteLine($"ERROR: Source directory does not exist: {sourcePath}");
            Environment.Exit(1);
        }

        try
        {
            sourcePath = Path.GetFullPath(sourcePath);
            replicaPath = Path.GetFullPath(replicaPath);
            logFilePath = Path.GetFullPath(logFilePath);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"ERROR: Invalid path provided: {ex.Message}");
            Environment.Exit(1);
        }

        Console.WriteLine("\n=== Folder Synchronization Tool ===");
        Console.WriteLine($"Source:       {sourcePath}");
        Console.WriteLine($"Replica:      {replicaPath}");
        Console.WriteLine($"Interval:     {interval} seconds");
        Console.WriteLine($"Log File:     {logFilePath}");
        Console.WriteLine("\nPress Ctrl+C to stop synchronization.\n");

        using var logger = new Logger(logFilePath);
        var synchronizer = new FolderSynchronizer(sourcePath, replicaPath, logger);

        var keepRunning = true;
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true;
            keepRunning = false;
            logger.Log("Synchronization stopped by user.");
            Console.WriteLine("\nShutting down...");
        };

        while (keepRunning)
        {
            synchronizer.Synchronize();

            if (keepRunning)
            {
                logger.Log($"Waiting {interval} seconds until next synchronization...\n");

                for (int i = 0; i < interval && keepRunning; i++)
                {
                    Thread.Sleep(1000);
                }
            }
        }

        logger.Log("Application terminated.");
    }

    static void PrintUsage()
    {
        Console.WriteLine("Usage: FolderSync <source_path> <replica_path> <interval_seconds> <log_file_path>");
        Console.WriteLine();
        Console.WriteLine("Arguments:");
        Console.WriteLine("  source_path       - Path to the source folder");
        Console.WriteLine("  replica_path      - Path to the replica folder");
        Console.WriteLine("  interval_seconds  - Synchronization interval in seconds (positive integer)");
        Console.WriteLine("  log_file_path     - Path to the log file");
        Console.WriteLine();
        Console.WriteLine("Example:");
        Console.WriteLine("  FolderSync C:\\MySource C:\\MyReplica 60 C:\\Logs\\sync.log");
    }
}
