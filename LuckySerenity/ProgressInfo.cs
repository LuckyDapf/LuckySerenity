namespace LuckySerenity;

public sealed class ProgressInfo
{
    public int TotalFiles { get; init; }
    public int ProcessedFiles { get; init; }
    public long TotalBytes { get; init; }
    public long ProcessedBytes { get; init; }
    public string CurrentFile { get; init; } = string.Empty;
    public TimeSpan Elapsed { get; init; }
    public TimeSpan Remaining { get; init; }

    public double SpeedBytesPerSecond => Elapsed.TotalSeconds > 0 ? ProcessedBytes / Elapsed.TotalSeconds : 0;

    public double PercentComplete
    {
        get
        {
            if (TotalBytes > 0)
            {
                return Math.Min(100.0, ProcessedBytes / (double)TotalBytes * 100.0);
            }

            if (TotalFiles > 0)
            {
                return Math.Min(100.0, ProcessedFiles / (double)TotalFiles * 100.0);
            }

            return 0.0;
        }
    }
}
