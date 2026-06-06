using System.Security.Cryptography;

namespace LuckySerenity;

public sealed class DecryptionService
{
    public async Task DecryptFileAsync(string encryptedFilePath, string destinationFilePath, string password, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        var temporaryFilePath = destinationFilePath + ".tmp";
        var destinationDirectory = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        try
        {
            await using (var encryptedStream = await OpenEncryptedFileAsync(encryptedFilePath, cancellationToken))
            {
                var header = await CryptoHelper.ReadHeaderAsync(encryptedStream, cancellationToken);
                var key = await CryptoHelper.DeriveKeyAsync(password, header.Salt, header.KdfType, cancellationToken);

                try
                {
                    await using var destinationStream = new FileStream(temporaryFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true);
                    await CryptoHelper.DecryptStreamAsync(encryptedStream, destinationStream, key, header.NoncePrefix, header.RawHeader, header.ChunkSize, progress, cancellationToken);
                    await destinationStream.FlushAsync(cancellationToken);

                    if (destinationStream.Length != header.OriginalLength)
                    {
                        throw new InvalidDataException("Длина расшифрованного файла не соответствует оригинальной длине из заголовка.");
                    }
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                }
            }

            File.Move(temporaryFilePath, destinationFilePath, overwrite: true);
            
            // Удаляем зашифрованный файл только после успешного перемещения расшифрованного файла
            try
            {
                File.Delete(encryptedFilePath);
            }
            catch
            {
                // Если удаление зашифрованного файла не удалось, оставляем расшифрованный файл и не считаем это критической ошибкой.
            }
        }
        catch
        {
            if (File.Exists(temporaryFilePath))
            {
                try
                {
                    File.Delete(temporaryFilePath);
                }
                catch
                {
                    // Игнорируем ошибки удаления временного файла
                }
            }

            throw;
        }
    }

    private static async Task<FileStream> OpenEncryptedFileAsync(string encryptedFilePath, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        var delay = TimeSpan.FromMilliseconds(200);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(encryptedFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, useAsync: true);
            }
            catch (IOException ex) when (attempt < maxAttempts && IsSharingViolation(ex))
            {
                await Task.Delay(delay, cancellationToken);
            }
        }
    }

    private static bool IsSharingViolation(IOException ex)
    {
        const int ERROR_SHARING_VIOLATION = 32;
        const int ERROR_LOCK_VIOLATION = 33;
        return (ex.HResult & 0xFFFF) is ERROR_SHARING_VIOLATION or ERROR_LOCK_VIOLATION;
    }
}
