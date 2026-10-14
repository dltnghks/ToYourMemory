using System;
using System.IO;
using System.Text;

public sealed class SaveFileStorage
{
    private const int MaximumFileBytes = 4 * 1024 * 1024;
    private readonly string directory;
    public SaveFileStorage(string directory)
    {
        this.directory = Path.GetFullPath(directory);
    }

    public string Read(string slotId, bool backup = false)
    {
        string path = GetPath(slotId, backup);
        if (!File.Exists(path))
        {
            return null;
        }

        if (new FileInfo(path).Length > MaximumFileBytes)
        {
            throw new IOException("저장 파일의 크기가 올바르지 않습니다.");
        }

        return File.ReadAllText(path, Encoding.UTF8);
    }

    public void Write(string slotId, string json, bool replaceCorruptPrimary = false)
    {
        if (string.IsNullOrWhiteSpace(json) || Encoding.UTF8.GetByteCount(json) > MaximumFileBytes)
        {
            throw new IOException("저장 내용이 올바르지 않습니다.");
        }

        Directory.CreateDirectory(directory);
        string path = GetPath(slotId);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(json);
            using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.ReadAllText(temporary, Encoding.UTF8) != json)
            {
                throw new IOException("저장 파일 쓰기 검증에 실패했습니다.");
            }

            if (File.Exists(path))
            {
                // A damaged primary must not replace a backup that was used for recovery.
                File.Replace(temporary, path, replaceCorruptPrimary ? null : GetPath(slotId, true));
            }
            else
            {
                File.Move(temporary, path);
            }
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public string GetPath(string slotId, bool backup = false)
    {
        if (string.IsNullOrEmpty(slotId) || slotId.Length > 48)
        {
            throw new ArgumentException("Invalid save slot.");
        }

        foreach (char character in slotId)
        {
            if (!(character >= 'a' && character <= 'z') && !(character >= '0' && character <= '9') && character != '_')
            {
                throw new ArgumentException("Invalid save slot.");
            }
        }

        return Path.Combine(directory, slotId + (backup ? ".backup.json" : ".json"));
    }
}
