using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace LuckySerenity;

public enum KdfType : byte
{
    Argon2id = 1,
    Pbkdf2Sha256 = 2
}

public sealed record FileHeader(KdfType KdfType, byte[] Salt, byte[] NoncePrefix, int ChunkSize, long OriginalLength, byte[] RawHeader);

public static class CryptoHelper
{
    public const int KeySize = 32;
    public const int SaltSize = 16;
    public const int NoncePrefixSize = 8;
    public const int DefaultChunkSize = 1 << 20;
    private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes("LSER");
    private const byte HeaderVersion = 1;
    private const int HeaderPrefixSize = 20;

    public static byte[] GenerateRandomBytes(int length)
    {
        var bytes = new byte[length];
        RandomNumberGenerator.Fill(bytes);
        return bytes;
    }

    public static async Task<(byte[] Key, KdfType UsedKdf)> DeriveKeyWithTypeAsync(string password, byte[] salt, CancellationToken cancellationToken)
    {
        try
        {
            var key = await DeriveArgon2idKeyAsync(password, salt, cancellationToken);
            return (key, KdfType.Argon2id);
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or DllNotFoundException or TypeInitializationException or NotSupportedException or MissingMethodException)
        {
            var fallbackKey = DerivePbkdf2Key(password, salt);
            return (fallbackKey, KdfType.Pbkdf2Sha256);
        }
    }

    public static async Task<byte[]> DeriveKeyAsync(string password, byte[] salt, KdfType kdfType, CancellationToken cancellationToken)
    {
        return kdfType switch
        {
            KdfType.Argon2id => await DeriveArgon2idKeyAsync(password, salt, cancellationToken),
            KdfType.Pbkdf2Sha256 => DerivePbkdf2Key(password, salt),
            _ => throw new InvalidDataException("Неизвестный тип KDF в заголовке.")
        };
    }

    private static Task<byte[]> DeriveArgon2idKeyAsync(string password, byte[] salt, CancellationToken cancellationToken)
    {
        var passwordBytes = Encoding.UTF8.GetBytes(password);
        return Task.Run(() =>
        {
            try
            {
                using var argon2 = new Argon2id(passwordBytes)
                {
                    Salt = salt,
                    DegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2),
                    MemorySize = 128 * 1024,
                    Iterations = 3
                };

                return argon2.GetBytes(KeySize);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(passwordBytes);
            }
        }, cancellationToken);
    }

    private static byte[] DerivePbkdf2Key(string password, byte[] salt)
    {
        using var deriveBytes = new Rfc2898DeriveBytes(password, salt, 150_000, HashAlgorithmName.SHA256);
        return deriveBytes.GetBytes(KeySize);
    }

    public static byte[] BuildHeader(KdfType kdfType, byte[] salt, byte[] noncePrefix, int chunkSize, long originalLength)
    {
        var headerLength = HeaderPrefixSize + salt.Length + noncePrefix.Length;
        var header = new byte[headerLength];
        var span = header.AsSpan();
        MagicBytes.CopyTo(span);
        span[4] = HeaderVersion;
        span[5] = (byte)kdfType;
        span[6] = (byte)salt.Length;
        span[7] = (byte)noncePrefix.Length;
        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(8, 4), chunkSize);
        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(12, 8), originalLength);
        salt.CopyTo(span.Slice(HeaderPrefixSize, salt.Length));
        noncePrefix.CopyTo(span.Slice(HeaderPrefixSize + salt.Length, noncePrefix.Length));
        return header;
    }

    public static async Task<FileHeader> ReadHeaderAsync(Stream source, CancellationToken cancellationToken)
    {
        var prefixBuffer = new byte[HeaderPrefixSize];
        await ReadExactAsync(source, prefixBuffer, 0, HeaderPrefixSize, cancellationToken);

        if (!(prefixBuffer[0] == MagicBytes[0] && prefixBuffer[1] == MagicBytes[1] && prefixBuffer[2] == MagicBytes[2] && prefixBuffer[3] == MagicBytes[3]))
        {
            throw new InvalidDataException("Файл не является поддерживаемым объектом LuckySerenity.");
        }

        if (prefixBuffer[4] != HeaderVersion)
        {
            throw new InvalidDataException("Неподдерживаемая версия файла.");
        }

        var kdfType = (KdfType)prefixBuffer[5];
        var saltLength = prefixBuffer[6];
        var noncePrefixLength = prefixBuffer[7];
        var chunkSize = BitConverter.ToInt32(prefixBuffer, 8);
        var originalLength = BitConverter.ToInt64(prefixBuffer, 12);

        if (saltLength != SaltSize || noncePrefixLength != NoncePrefixSize || chunkSize <= 0 || chunkSize > 1 << 24)
        {
            throw new InvalidDataException("Недопустимый формат заголовка.");
        }

        var headerLength = HeaderPrefixSize + saltLength + noncePrefixLength;
        var headerBuffer = new byte[headerLength];
        prefixBuffer.CopyTo(headerBuffer, 0);
        await ReadExactAsync(source, headerBuffer, HeaderPrefixSize, saltLength + noncePrefixLength, cancellationToken);

        var salt = new byte[saltLength];
        var noncePrefix = new byte[noncePrefixLength];
        Array.Copy(headerBuffer, HeaderPrefixSize, salt, 0, saltLength);
        Array.Copy(headerBuffer, HeaderPrefixSize + saltLength, noncePrefix, 0, noncePrefixLength);

        return new FileHeader(kdfType, salt, noncePrefix, chunkSize, originalLength, headerBuffer);
    }

    public static async Task<long> ReadOriginalLengthAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, useAsync: true);
        var header = await ReadHeaderAsync(stream, cancellationToken);
        return header.OriginalLength;
    }

    public static async Task EncryptStreamAsync(Stream input, Stream output, byte[] key, byte[] noncePrefix, byte[] associatedData, int chunkSize, IProgress<long>? fileProgress, CancellationToken cancellationToken)
    {
        using var aesGcm = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        var buffer = new byte[chunkSize];
        var tagBuffer = new byte[AesGcm.TagByteSizes.MaxSize];
        int chunkIndex = 0;

        while (true)
        {
            var bytesRead = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            var cipherBuffer = new byte[bytesRead];
            var nonce = BuildNonce(noncePrefix, chunkIndex);
            aesGcm.Encrypt(nonce, buffer.AsSpan(0, bytesRead), cipherBuffer, tagBuffer, associatedData);
            await output.WriteAsync(BitConverter.GetBytes(bytesRead), 0, 4, cancellationToken);
            await output.WriteAsync(cipherBuffer, 0, bytesRead, cancellationToken);
            await output.WriteAsync(tagBuffer, 0, tagBuffer.Length, cancellationToken);
            fileProgress?.Report(bytesRead);
            chunkIndex++;
        }
    }

    public static async Task DecryptStreamAsync(Stream input, Stream output, byte[] key, byte[] noncePrefix, byte[] associatedData, int chunkSize, IProgress<long>? fileProgress, CancellationToken cancellationToken)
    {
        using var aesGcm = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        var lengthBuffer = new byte[4];
        var tagBuffer = new byte[AesGcm.TagByteSizes.MaxSize];
        int chunkIndex = 0;

        while (true)
        {
            var readLength = await input.ReadAsync(lengthBuffer, 0, 4, cancellationToken);
            if (readLength == 0)
            {
                break;
            }

            if (readLength < 4)
            {
                throw new InvalidDataException("Поврежденный поток данных.");
            }

            var chunkLength = BitConverter.ToInt32(lengthBuffer, 0);
            if (chunkLength <= 0 || chunkLength > chunkSize)
            {
                throw new InvalidDataException("Неправильный размер блока данных.");
            }

            var nonce = BuildNonce(noncePrefix, chunkIndex);
            var cipherBuffer = new byte[chunkLength];
            await ReadExactAsync(input, cipherBuffer, 0, chunkLength, cancellationToken);
            await ReadExactAsync(input, tagBuffer, 0, tagBuffer.Length, cancellationToken);
            var plaintext = new byte[chunkLength];
            aesGcm.Decrypt(nonce, cipherBuffer, tagBuffer, plaintext, associatedData);
            await output.WriteAsync(plaintext, 0, plaintext.Length, cancellationToken);
            fileProgress?.Report(chunkLength);
            chunkIndex++;
        }
    }

    private static byte[] BuildNonce(byte[] noncePrefix, int chunkIndex)
    {
        var nonce = new byte[12];
        noncePrefix.CopyTo(nonce, 0);
        BinaryPrimitives.WriteInt32LittleEndian(nonce.AsSpan(8, 4), chunkIndex);
        return nonce;
    }

    private static async Task ReadExactAsync(Stream source, byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < count)
        {
            var bytesRead = await source.ReadAsync(buffer, offset + totalRead, count - totalRead, cancellationToken);
            if (bytesRead == 0)
            {
                throw new EndOfStreamException("Не удалось прочитать нужное количество данных.");
            }

            totalRead += bytesRead;
        }
    }
}
