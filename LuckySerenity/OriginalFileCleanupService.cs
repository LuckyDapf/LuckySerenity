namespace LuckySerenity;

public sealed class OriginalFileCleanupService
{
    public Task<int> DeleteOriginalFilesAsync(string rootPath, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            int deletedCount = 0;

            try
            {
                var encryptedFiles = Directory.EnumerateFiles(rootPath, "*.enc", SearchOption.AllDirectories);

                foreach (var encryptedFile in encryptedFiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    // Для файла "document.txt.enc" получаем исходный путь "document.txt"
                    var originalPath = Path.GetExtension(encryptedFile).Equals(".enc", StringComparison.OrdinalIgnoreCase)
                        ? encryptedFile[..^4]
                        : encryptedFile;

                    if (File.Exists(originalPath))
                    {
                        try
                        {
                            File.Delete(originalPath);
                            deletedCount++;
                        }
                        catch (IOException ex)
                        {
                            // Файл может быть заблокирован, пропускаем
                            System.Diagnostics.Debug.WriteLine($"Не удалось удалить {originalPath}: {ex.Message}");
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }

            return deletedCount;
        }, cancellationToken);
    }
}
