using System.Diagnostics;

namespace LuckySerenity;

public sealed class FileProcessor
{
    private readonly EncryptionService _encryptionService = new();
    private readonly DecryptionService _decryptionService = new();

    public async Task<IReadOnlyList<string>> ProcessDirectoryAsync(string rootPath, bool encrypt, string password, bool useExtensionFilter, IReadOnlyList<string> extensionFilters, Action<string> log, IProgress<ProgressInfo> progress, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException("Указанная папка не найдена.");
        }

        var files = encrypt
            ? EnumerateFilesSafe(rootPath, "*", SearchOption.AllDirectories)
                .Where(path => !IsEncryptedFile(path) && (!useExtensionFilter || extensionFilters.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))
                .ToList()
            : EnumerateFilesSafe(rootPath, "*.enc", SearchOption.AllDirectories).ToList();

        var totalBytes = await MeasureTotalSizeAsync(files, encrypt, rootPath, log, cancellationToken);
        var totalFiles = files.Count;
        var processedBytes = 0L;
        var processedFiles = 0;
        var stopwatch = Stopwatch.StartNew();
        var errors = new List<string>();

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativeName = Path.GetRelativePath(rootPath, file);

            log($"Начинаю {(encrypt ? "шифрование" : "расшифровку")} файла: {relativeName}");
            ReportProgress(totalFiles, processedFiles, totalBytes, processedBytes, relativeName, stopwatch, progress);

            try
            {
                if (encrypt)
                {
                    var destination = file + ".enc";
                    await _encryptionService.EncryptFileAsync(file, destination, password, new Progress<long>(delta =>
                    {
                        processedBytes += delta;
                        ReportProgress(totalFiles, processedFiles, totalBytes, processedBytes, relativeName, stopwatch, progress);
                    }), cancellationToken);
                }
                else
                {
                    var destination = Path.ChangeExtension(file, null) ?? file;
                    await _decryptionService.DecryptFileAsync(file, destination, password, new Progress<long>(delta =>
                    {
                        processedBytes += delta;
                        ReportProgress(totalFiles, processedFiles, totalBytes, processedBytes, relativeName, stopwatch, progress);
                    }), cancellationToken);
                }

                processedFiles++;
                log($"Файл завершён: {relativeName}");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                errors.Add($"{relativeName}: {exception.Message}");
                log($"Ошибка файла {relativeName}: {exception.Message}");
            }
        }

        ReportProgress(totalFiles, processedFiles, totalBytes, processedBytes, string.Empty, stopwatch, progress);
        return errors;
    }

    private static bool IsEncryptedFile(string path)
    {
        return Path.GetExtension(path).Equals(".enc", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<long> MeasureTotalSizeAsync(List<string> files, bool encrypt, string rootPath, Action<string> log, CancellationToken cancellationToken)
    {
        var total = 0L;

        if (encrypt)
        {
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch (Exception exception)
                {
                    log($"Не удалось получить размер файла {Path.GetRelativePath(rootPath, file)}: {exception.Message}");
                }
            }

            return total;
        }

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                total += await CryptoHelper.ReadOriginalLengthAsync(file, cancellationToken);
            }
            catch (Exception exception)
            {
                log($"Не удалось прочитать заголовок {Path.GetRelativePath(rootPath, file)}: {exception.Message}");
            }
        }

        return total;
    }

    private static void ReportProgress(int totalFiles, int processedFiles, long totalBytes, long processedBytes, string currentFile, Stopwatch stopwatch, IProgress<ProgressInfo> progress)
    {
        var elapsed = stopwatch.Elapsed;
        var remaining = TimeSpan.Zero;

        if (processedBytes > 0 && elapsed.TotalSeconds > 0)
        {
            var speed = processedBytes / elapsed.TotalSeconds;
            var remainingBytes = Math.Max(0, totalBytes - processedBytes);
            remaining = TimeSpan.FromSeconds(remainingBytes / Math.Max(1, speed));
        }

        progress.Report(new ProgressInfo
        {
            TotalFiles = totalFiles,
            ProcessedFiles = processedFiles,
            TotalBytes = totalBytes,
            ProcessedBytes = processedBytes,
            CurrentFile = currentFile,
            Elapsed = elapsed,
            Remaining = remaining
        });
    }

    private static IEnumerable<string> EnumerateFilesSafe(string rootPath, string searchPattern, SearchOption searchOption)
    {
        var queue = new Queue<string>();
        queue.Enqueue(rootPath);

        while (queue.Count > 0)
        {
            var currentFolder = queue.Dequeue();

            IEnumerable<string>? files = null;
            try
            {
                files = Directory.EnumerateFiles(currentFolder, searchPattern);
            }
            catch
            {
            }

            if (files is not null)
            {
                foreach (var file in files)
                {
                    yield return file;
                }
            }

            if (searchOption == SearchOption.AllDirectories)
            {
                IEnumerable<string>? directories = null;
                try
                {
                    directories = Directory.EnumerateDirectories(currentFolder);
                }
                catch
                {
                }

                if (directories is not null)
                {
                    foreach (var directory in directories)
                    {
                        queue.Enqueue(directory);
                    }
                }
            }
        }
    }
}
