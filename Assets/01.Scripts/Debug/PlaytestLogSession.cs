#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using System.Text;
using UnityEngine;

public sealed class PlaytestLogSession : IDisposable
{
    public const long DefaultByteLimit = 32L * 1024L * 1024L;

    private readonly TextWriter writer;
    private readonly string sessionId;
    private readonly long byteLimit;
    private long bytesWritten;
    private long sequence;
    private bool disposed;

    public bool IsAccepting { get; private set; } = true;
    public string LastError { get; private set; }

    public PlaytestLogSession(TextWriter writer, string sessionId, long byteLimit = DefaultByteLimit)
    {
        this.writer = writer ?? throw new ArgumentNullException(nameof(writer));
        this.sessionId = sessionId;
        this.byteLimit = byteLimit;
    }

    public bool TryWrite(PlaytestLogEntry entry)
    {
        if (!IsAccepting || disposed || entry == null)
        {
            return false;
        }

        try
        {
            entry.sessionId = sessionId;
            entry.sequence = sequence + 1;
            entry.reason = Limit(entry.reason, 4000);
            entry.value = Limit(entry.value, 2000);
            entry.stackTrace = Limit(entry.stackTrace, 8000);
            entry.source = Limit(entry.source, 1000);
            string json = JsonUtility.ToJson(entry);
            long byteCount = Encoding.UTF8.GetByteCount(json) + Encoding.UTF8.GetByteCount(writer.NewLine);
            if (bytesWritten + byteCount > byteLimit)
            {
                IsAccepting = false;
                LastError = "The session reached its log size limit.";
                return false;
            }

            writer.WriteLine(json);
            sequence++;
            bytesWritten += byteCount;
            return true;
        }
        catch (Exception exception)
        {
            IsAccepting = false;
            LastError = exception.Message;
            return false;
        }
    }

    public void Flush()
    {
        if (disposed)
        {
            return;
        }

        try
        {
            writer.Flush();
        }
        catch (Exception exception)
        {
            IsAccepting = false;
            LastError = exception.Message;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        Flush();
        disposed = true;
        IsAccepting = false;
        try
        {
            writer.Dispose();
        }
        catch (Exception exception)
        {
            LastError = exception.Message;
        }
    }

    private static string Limit(string value, int maximumLength)
    {
        return value != null && value.Length > maximumLength ? value.Substring(0, maximumLength) : value;
    }
}
#endif
