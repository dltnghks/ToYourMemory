#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public sealed class PlaytestLogUploadQueue
{
    private const int MaximumBatchBytes = 128 * 1024;
    private const int MaximumLineBytes = 128 * 1024;
    private readonly string directory;
    public string LastError { get; private set; }

    [Serializable]
    public sealed class Batch
    {
        public int protocolVersion = 1;
        public bool developmentBuild = true;
        public bool editor;
        public string uploadToken;
        public string batchId;
        public string sessionId;
        public PlaytestLogEntry[] entries;
        [NonSerialized] public string filePath;
        [NonSerialized] public long nextOffset;
    }

    [Serializable]
    public sealed class Receipt
    {
        public bool ok;
        public string batchId;
        public string sessionId;
        public int accepted;
        public int duplicates;
        public string error;
    }

    [Serializable]
    private sealed class Checkpoint
    {
        public string sessionId;
        public long offset;
        public long sequence;
    }

    public PlaytestLogUploadQueue(string directory)
    {
        this.directory = directory;
    }

    public bool TryReadNextBatch(int maximumEntries, out Batch batch)
    {
        batch = null;
        LastError = null;
        if (!Directory.Exists(directory))
        {
            return false;
        }

        string[] paths;
        try
        {
            paths = Directory.GetFiles(directory, "*.jsonl");
        }
        catch (Exception exception)
        {
            LastError = exception.Message;
            return false;
        }
        Array.Sort(paths, StringComparer.Ordinal);
        foreach (string path in paths)
        {
            try
            {
                if (TryReadBatch(path, Math.Max(1, Math.Min(50, maximumEntries)), out batch))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                LastError = Path.GetFileName(path) + ": " + exception.Message;
            }
        }

        return false;
    }

    private static bool TryReadBatch(string path, int maximumEntries, out Batch batch)
    {
        batch = null;
        using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            string header = ReadCompleteLine(stream);
            if (header == null)
            {
                return false;
            }

            PlaytestLogEntry first = JsonUtility.FromJson<PlaytestLogEntry>(header);
            if (first == null || first.eventName != PlaytestEventNames.SessionStarted || first.environment == null ||
                !first.environment.developmentBuild || first.environment.editor || string.IsNullOrEmpty(first.sessionId))
            {
                return false;
            }

            string checkpointPath = path + ".uploaded.json";
            Checkpoint checkpoint = File.Exists(checkpointPath)
                ? JsonUtility.FromJson<Checkpoint>(File.ReadAllText(checkpointPath, Encoding.UTF8)) : new Checkpoint();
            if (checkpoint == null || checkpoint.offset < 0 || checkpoint.offset > stream.Length ||
                (checkpoint.offset > 0 && checkpoint.sessionId != first.sessionId))
            {
                throw new InvalidDataException("Upload checkpoint does not match the log file.");
            }

            stream.Position = checkpoint.offset;
            List<PlaytestLogEntry> entries = new List<PlaytestLogEntry>();
            long nextOffset = checkpoint.offset;
            long previousSequence = checkpoint.sequence;
            long startingOffset = stream.Position;
            while (entries.Count < maximumEntries)
            {
                long lineStart = stream.Position;
                string line = ReadCompleteLine(stream);
                if (line == null)
                {
                    break;
                }

                if (entries.Count > 0 && stream.Position - startingOffset > MaximumBatchBytes)
                {
                    break;
                }

                PlaytestLogEntry entry = JsonUtility.FromJson<PlaytestLogEntry>(line);
                if (entry == null || entry.sessionId != first.sessionId || entry.sequence != previousSequence + 1)
                {
                    throw new InvalidDataException("The log contains an invalid session or event sequence at byte " + lineStart + ".");
                }

                entries.Add(entry);
                previousSequence = entry.sequence;
                nextOffset = stream.Position;
            }

            if (entries.Count == 0)
            {
                return false;
            }

            batch = new Batch
            {
                filePath = path,
                sessionId = first.sessionId,
                entries = entries.ToArray(),
                nextOffset = nextOffset,
                batchId = first.sessionId + ":" + entries[0].sequence + ":" + entries[entries.Count - 1].sequence
            };
            return true;
        }
    }

    public bool Confirm(Batch batch, Receipt receipt)
    {
        if (!IsValidReceipt(batch, receipt))
        {
            return false;
        }

        string path = batch.filePath + ".uploaded.json";
        string temporaryPath = path + ".tmp";
        Checkpoint checkpoint = new Checkpoint { sessionId = batch.sessionId, offset = batch.nextOffset,
            sequence = batch.entries[batch.entries.Length - 1].sequence };
        try
        {
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(checkpoint), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, null);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
            return true;
        }
        catch (Exception exception)
        {
            LastError = exception.Message;
            return false;
        }
    }

    public static bool IsValidReceipt(Batch batch, Receipt receipt)
    {
        return batch != null && batch.entries != null && batch.entries.Length > 0 && receipt != null && receipt.ok &&
            receipt.batchId == batch.batchId && receipt.sessionId == batch.sessionId && receipt.accepted >= 0 && receipt.duplicates >= 0 &&
            receipt.accepted + receipt.duplicates == batch.entries.Length;
    }

    private static string ReadCompleteLine(FileStream stream)
    {
        using (MemoryStream line = new MemoryStream())
        {
            int value;
            while ((value = stream.ReadByte()) >= 0)
            {
                if (value == '\n')
                {
                    byte[] bytes = line.ToArray();
                    int length = bytes.Length > 0 && bytes[bytes.Length - 1] == '\r' ? bytes.Length - 1 : bytes.Length;
                    return Encoding.UTF8.GetString(bytes, 0, length);
                }

                if (line.Length >= MaximumLineBytes)
                {
                    throw new InvalidDataException("The log line exceeds the upload limit.");
                }
                line.WriteByte((byte)value);
            }
        }

        return null;
    }
}
#endif
