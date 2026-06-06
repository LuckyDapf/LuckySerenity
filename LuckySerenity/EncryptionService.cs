using System.Security.Cryptography;

namespace LuckySerenity;

public sealed class EncryptionService
{
    public async Task EncryptFileAsync(string sourceFilePath, string destinationFilePath, string password, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        var sourceInfo = new FileInfo(sourceFilePath);
        var salt = CryptoHelper.GenerateRandomBytes(CryptoHelper.SaltSize);
        var noncePrefix = CryptoHelper.GenerateRandomBytes(CryptoHelper.NoncePrefixSize);
        var (key, usedKdf) = await CryptoHelper.DeriveKeyWithTypeAsync(password, salt, cancellationToken);
        var header = CryptoHelper.BuildHeader(usedKdf, salt, noncePrefix, CryptoHelper.DefaultChunkSize, sourceInfo.Length);

        var temporaryFilePath = destinationFilePath + ".tmp";
        var destinationDirectory = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        try
        {
            await using (var sourceStream = await OpenSourceFileAsync(sourceFilePath, cancellationToken))
            await using (var destinationStream = new FileStream(temporaryFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            {
                await destinationStream.WriteAsync(header, 0, header.Length, cancellationToken);
                await CryptoHelper.EncryptStreamAsync(sourceStream, destinationStream, key, noncePrefix, header, CryptoHelper.DefaultChunkSize, progress, cancellationToken);
                await destinationStream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryFilePath, destinationFilePath, overwrite: true);
            // Исходный файл оставляем - пользователь удалит его сам через кнопку "Удалить оригиналы"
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
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static async Task<FileStream> OpenSourceFileAsync(string sourceFilePath, CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        var delay = TimeSpan.FromMilliseconds(200);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, useAsync: true);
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
